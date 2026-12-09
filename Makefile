SHELL := /bin/bash
.ONESHELL:
.SHELLFLAGS := -euo pipefail -c
.DEFAULT_GOAL := help
.NOTPARALLEL:

MAKEFLAGS += --no-print-directory

# Do not use `make -n` as a dry run: GNU make executes recipe lines that invoke
# $(MAKE), so recursive targets would still run. Validate with `make check` and
# `make check-manifests` instead.

KUBECTL ?= kubectl
HELM ?= helm
ANSIBLE_PLAYBOOK ?= ansible-playbook
ANSIBLE_GALAXY ?= ansible-galaxy
ANSIBLE_LINT ?= ansible-lint
PYTHON ?= python3

K8S_DIR ?= deploy/kubernetes
INGRESS_DIR ?= $(K8S_DIR)/resources/ingress
SECRETS_DIR ?= $(K8S_DIR)/resources/secrets
CONFIGS_DIR ?= $(K8S_DIR)/resources/configs
ARGOCD_APP ?= deploy/argocd/application.yaml
VERIFY_SCRIPT ?= scripts/verify-deployment.py
ANSIBLE_DIR ?= ansible
ANSIBLE_INVENTORY ?= inventory/development/inventory.ini
KEYCLOAK_URL ?= http://localhost:8080
VAULT_ARGS ?= --ask-vault-pass

# deploy-all and deploy-platform set this to 1 for their nested targets so the
# shared preparation runs exactly once. A target invoked on its own runs it too.
PREPARED ?= 0

REQUIRED_SECRET_MANIFESTS := \
	$(SECRETS_DIR)/postgresql-secret.yaml \
	$(SECRETS_DIR)/rabbitmq-secret.yaml \
	$(SECRETS_DIR)/keycloak-secret.yaml \
	$(SECRETS_DIR)/jenkins-admin-secret.yaml \
	$(SECRETS_DIR)/services-secrets.yaml

# One Deployment per application service; the gateway also serves the frontend.
BACKEND_SERVICES := \
	product-service \
	auth-service \
	supplier-service \
	inventory-service \
	reporting-service \
	procurement-service \
	notification-service

MONITORING_RELEASE ?= monitoring
MONITORING_NAMESPACE ?= monitoring
# htpasswd payload for the Traefik BasicAuth protecting Prometheus and
# Alertmanager. It holds credential hashes, is git-ignored, and is passed to
# Helm with --set-file. Override the path with MONITORING_BASIC_AUTH_FILE.
MONITORING_BASIC_AUTH_FILE ?= $(SECRETS_DIR)/monitoring-basic-auth.htpasswd
MONITORING_BASIC_AUTH_USER ?= admin

.PHONY: help
.PHONY: check check-tools check-helm check-ansible-syntax check-ansible-lint
.PHONY: check-kubernetes-source check-manifests
.PHONY: preflight check-required-paths check-cluster-reachable
.PHONY: prep ensure-prep namespaces secrets-apply configs-apply secrets-verify keycloak-secrets-verify
.PHONY: traefik traefik-wait argocd argocd-wait argocd-application-wait
.PHONY: postgres postgres-wait postgres-provision postgres-provision-with-port-forward
.PHONY: rabbitmq rabbitmq-wait keycloak keycloak-wait keycloak-realm keycloak-realm-with-port-forward
.PHONY: jenkins jenkins-wait monitoring monitoring-deps
.PHONY: require-monitoring-auth monitoring-basic-auth
.PHONY: require-traefik require-postgres require-rabbitmq require-keycloak require-keycloak-secrets
.PHONY: apply-backend apply-gateway gateway-wait apply-rabbitmq-ingress apply-keycloak-ingress
.PHONY: apply-jenkins-ingress apply-services-ingress apply-argocd-app apply-argocd-ingress
.PHONY: deploy-all deploy-traefik deploy-db deploy-rabbitmq deploy-keycloak
.PHONY: deploy-platform deploy-backend deploy-frontend deploy-gateway deploy-ingress deploy-monitoring
.PHONY: deploy-jenkins deploy-argocd
.PHONY: apps-wait-backend
.PHONY: verify verify-traefik verify-db verify-rabbitmq verify-keycloak verify-platform verify-monitoring verify-jenkins verify-argocd

help:
	@echo "DEPI GB deployment"
	@echo ""
	@echo "Full deployment (common prep, Traefik, database, RabbitMQ, Keycloak, platform):"
	@echo "  make deploy-all"
	@echo ""
	@echo "Independent component targets (safe to run alone, idempotent):"
	@echo "  make deploy-traefik     Traefik ingress controller"
	@echo "  make deploy-db          PostgreSQL + Ansible database/user provisioning"
	@echo "  make deploy-rabbitmq    RabbitMQ + management Ingress"
	@echo "  make deploy-keycloak    Keycloak + realm/clients + Ingress (needs PostgreSQL)"
	@echo "  make deploy-platform    Backend, frontend, gateway, Ingress"
	@echo "  make deploy-jenkins     Jenkins + Ingress (never part of deploy-all)"
	@echo "  make deploy-argocd      Argo CD + Application + Ingress (never part of deploy-all)"
	@echo "  make deploy-monitoring  Monitoring stack (never part of deploy-all)"
	@echo "  make monitoring-basic-auth  Create the required monitoring BasicAuth file (0600)"
	@echo ""
	@echo "Monitoring needs a git-ignored htpasswd file (default below)."
	@echo "  MONITORING_BASIC_AUTH_FILE=$(MONITORING_BASIC_AUTH_FILE)"
	@echo ""
	@echo "Platform sub-targets:"
	@echo "  make deploy-backend  make deploy-frontend  make deploy-gateway"
	@echo "  make deploy-ingress"
	@echo ""
	@echo "Verification (read-only):"
	@echo "  make verify             Everything deploy-all installs"
	@echo "  make verify-traefik verify-db verify-rabbitmq verify-keycloak verify-platform"
	@echo "  make verify-jenkins verify-argocd verify-monitoring"
	@echo ""
	@echo "Static checks:"
	@echo "  make check  make check-manifests  make check-ansible-lint"
	@echo "  make preflight  make prep"

# ---------------------------------------------------------------------------
# Static checks and preflight
# ---------------------------------------------------------------------------

check: check-helm check-kubernetes-source check-ansible-syntax

check-tools:
	@set -euo pipefail
	kubectl_command="$(KUBECTL)"
	helm_command="$(HELM)"
	ansible_playbook="$(ANSIBLE_PLAYBOOK)"
	ansible_galaxy="$(ANSIBLE_GALAXY)"
	python_command="$(PYTHON)"

	check_tool() {
		tool="$$1"
		label="$$2"
		command -v "$$tool" >/dev/null 2>&1 || {
			echo "missing tool: $$label" >&2
			exit 1
		}
	}

	check_tool "$$kubectl_command" kubectl
	check_tool "$$helm_command" helm
	check_tool "$$ansible_playbook" ansible-playbook
	check_tool "$$ansible_galaxy" ansible-galaxy
	check_tool python3 python3
	check_tool "$$python_command" python3
	check_tool find find
	check_tool grep grep
	check_tool sleep sleep
	"$$python_command" -c 'import yaml' || {
		echo "missing Python dependency: yaml" >&2
		exit 1
	}

check-helm:
	@set -euo pipefail
	charts=(traefik argocd postgresql rabbitmq keycloak jenkins monitoring)
	for chart in "$${charts[@]}"; do
		if [ "$$chart" = argocd ]; then values="values.yaml"; else values="values-k8s.yaml"; fi
		if [ "$$chart" = monitoring ]; then
			# BasicAuth users are required at install time and are never committed.
			# A non-secret placeholder is enough for lint/template rendering.
			$(HELM) lint "$(K8S_DIR)/helm/$$chart" -f "$(K8S_DIR)/helm/$$chart/$$values" --set basicAuth.users=lint-only
		else
			$(HELM) lint "$(K8S_DIR)/helm/$$chart" -f "$(K8S_DIR)/helm/$$chart/$$values"
		fi
	done
	$(HELM) template traefik "$(K8S_DIR)/helm/traefik" -n traefik -f "$(K8S_DIR)/helm/traefik/values-k8s.yaml" >/dev/null
	$(HELM) template argocd "$(K8S_DIR)/helm/argocd" -n argocd -f "$(K8S_DIR)/helm/argocd/values.yaml" >/dev/null
	$(HELM) template postgresql "$(K8S_DIR)/helm/postgresql" -n infra -f "$(K8S_DIR)/helm/postgresql/values-k8s.yaml" >/dev/null
	$(HELM) template rabbitmq "$(K8S_DIR)/helm/rabbitmq" -n infra -f "$(K8S_DIR)/helm/rabbitmq/values-k8s.yaml" >/dev/null
	$(HELM) template keycloak "$(K8S_DIR)/helm/keycloak" -n infra -f "$(K8S_DIR)/helm/keycloak/values-k8s.yaml" >/dev/null
	$(HELM) template jenkins "$(K8S_DIR)/helm/jenkins" -n infra -f "$(K8S_DIR)/helm/jenkins/values-k8s.yaml" >/dev/null
	$(HELM) template monitoring "$(K8S_DIR)/helm/monitoring" -n monitoring -f "$(K8S_DIR)/helm/monitoring/values-k8s.yaml" --set basicAuth.users=lint-only >/dev/null

check-ansible-syntax:
	@cd "$(ANSIBLE_DIR)"
	@if [ -z "$${ANSIBLE_VAULT_PASSWORD_FILE:-}" ]; then \
		echo "Skipping Ansible syntax check: set ANSIBLE_VAULT_PASSWORD_FILE to decrypt ansible/vault."; \
		exit 0; \
	fi
	$(ANSIBLE_PLAYBOOK) -i "$(ANSIBLE_INVENTORY)" --syntax-check \
		playbooks/postgres.yml playbooks/keycloak.yml

# Optional: the repository keeps ansible-lint's default rules, and a few existing
# role findings remain. Run it explicitly instead of blocking every deployment.
check-ansible-lint:
	@cd "$(ANSIBLE_DIR)"
	$(ANSIBLE_LINT) roles inventory

check-kubernetes-source:
	$(PYTHON) scripts/check-kubernetes-source.py "$(K8S_DIR)" "$(ARGOCD_APP)"

# Client-side manifest validation. Needs kubectl but no reachable cluster.
check-manifests:
	@set -euo pipefail
	validate_dir() {
		directory="$$1"
		while IFS= read -r -d '' file; do
			case "$$file" in *.example.yaml|*.example.yml) continue ;; esac
			$(KUBECTL) apply --dry-run=client -f "$$file" >/dev/null
		done < <(
			find "$$directory" -type f \( -name '*.yaml' -o -name '*.yml' \) \
				! -name '*.example.yaml' ! -name '*.example.yml' -print0
		)
	}
	validate_dir "$(K8S_DIR)/k8s/services"
	validate_dir "$(K8S_DIR)/k8s/gateway"
	validate_dir "$(K8S_DIR)/resources/namespaces"
	validate_dir "$(CONFIGS_DIR)"
	validate_dir "$(INGRESS_DIR)"
	$(KUBECTL) apply --dry-run=client -f "$(ARGOCD_APP)" >/dev/null
	@echo "All manifests pass client-side validation."

check-cluster-reachable:
	@$(KUBECTL) cluster-info >/dev/null
	@echo "Kubernetes cluster is reachable."

check-required-paths:
	@set -euo pipefail
	fail() { echo "ERROR: $$*" >&2; exit 1; }
	need_file() { [ -f "$$1" ] || fail "required file missing: $$1"; }
	need_dir() { [ -d "$$1" ] || fail "required directory missing: $$1"; }

	k8s="$(K8S_DIR)"
	need_dir "$$k8s/k8s/gateway"
	need_dir "$$k8s/k8s/services"
	need_dir "$$k8s/helm/traefik"
	need_file "$$k8s/helm/traefik/Chart.yaml"
	need_file "$$k8s/helm/traefik/values-k8s.yaml"
	need_dir "$$k8s/helm/postgresql"
	need_file "$$k8s/helm/postgresql/Chart.yaml"
	need_file "$$k8s/helm/postgresql/values-k8s.yaml"
	need_dir "$$k8s/helm/rabbitmq"
	need_file "$$k8s/helm/rabbitmq/Chart.yaml"
	need_file "$$k8s/helm/rabbitmq/values-k8s.yaml"
	need_dir "$$k8s/helm/keycloak"
	need_file "$$k8s/helm/keycloak/Chart.yaml"
	need_file "$$k8s/helm/keycloak/values-k8s.yaml"
	need_dir "$$k8s/helm/jenkins"
	need_file "$$k8s/helm/jenkins/Chart.yaml"
	need_file "$$k8s/helm/jenkins/values-k8s.yaml"
	need_dir "$$k8s/helm/argocd"
	need_file "$$k8s/helm/argocd/Chart.yaml"
	need_file "$$k8s/helm/argocd/values.yaml"
	need_dir "$$k8s/helm/monitoring"
	need_file "$$k8s/helm/monitoring/Chart.yaml"
	need_file "$$k8s/helm/monitoring/values-k8s.yaml"
	need_dir "$$k8s/resources/namespaces"
	need_file "$$k8s/resources/namespaces/monitoring.yaml"
	need_dir "$(SECRETS_DIR)"
	need_dir "$(CONFIGS_DIR)"
	need_dir "$(INGRESS_DIR)/services"
	need_dir "$(INGRESS_DIR)/keycloak"
	need_dir "$(INGRESS_DIR)/rabbitmq"
	need_dir "$(INGRESS_DIR)/jenkins"
	need_dir "$(INGRESS_DIR)/argocd"
	need_file "$(ARGOCD_APP)"
	need_file "$(VERIFY_SCRIPT)"

	for file in $(REQUIRED_SECRET_MANIFESTS); do
		need_file "$$file"
	done

	ansible_dir="$(ANSIBLE_DIR)"
	need_dir "$$ansible_dir"
	need_dir "$$ansible_dir/playbooks"
	need_file "$$ansible_dir/playbooks/postgres.yml"
	need_file "$$ansible_dir/playbooks/keycloak.yml"
	need_dir "$$ansible_dir/vault"
	need_file "$$ansible_dir/vault/database.yml"
	if grep -Fq '../vault/keycloak.yml' "$$ansible_dir/playbooks/keycloak.yml"; then
		need_file "$$ansible_dir/vault/keycloak.yml"
	fi

	inventory="$(ANSIBLE_INVENTORY)"
	case "$$inventory" in
		/*) need_file "$$inventory" ;;
		*) need_file "$$ansible_dir/$$inventory" ;;
	esac

preflight:
	@$(MAKE) check-tools
	@$(MAKE) check-required-paths
	@$(MAKE) check
	@$(MAKE) check-cluster-reachable

# ---------------------------------------------------------------------------
# Shared Kubernetes preparation (namespaces, Secrets, ConfigMaps)
# ---------------------------------------------------------------------------

prep: preflight namespaces secrets-apply configs-apply secrets-verify
	@echo "Common Kubernetes preparation complete."

ensure-prep:
	@if [ "$(PREPARED)" != "1" ]; then \
		echo "Running shared preparation (namespaces, Secrets, ConfigMaps)..."; \
		$(MAKE) prep; \
	else \
		echo "Shared preparation already completed by the invoking target."; \
	fi

namespaces:
	@set -euo pipefail
	namespace_dir="$(K8S_DIR)/resources/namespaces"
	while IFS= read -r -d '' file; do
		case "$$file" in *.example.yaml|*.example.yml) continue ;; esac
		$(KUBECTL) apply -f "$$file"
	done < <(
		find "$$namespace_dir" -type f \( -name '*.yaml' -o -name '*.yml' \) \
			! -name '*.example.yaml' ! -name '*.example.yml' -print0
	)

secrets-apply:
	@set -euo pipefail
	secrets_dir="$(SECRETS_DIR)"
	[ -d "$$secrets_dir" ] || { echo "required directory missing: $$secrets_dir" >&2; exit 1; }
	applied=0

	while IFS= read -r -d '' file; do
		case "$$file" in *.example.yaml|*.example.yml) continue ;; esac
		echo "Applying Secret manifest: $$file"
		$(KUBECTL) apply -f "$$file"
		applied=$$((applied + 1))
	done < <(
		find "$$secrets_dir" -type f \( -name '*.yaml' -o -name '*.yml' \) \
			! -name '*.example.yaml' ! -name '*.example.yml' -print0
	)

	if [ "$$applied" -eq 0 ]; then
		echo "no real Secret manifests found in $$secrets_dir" >&2
		exit 1
	fi

configs-apply:
	@set -euo pipefail
	configs_dir="$(CONFIGS_DIR)"
	[ -d "$$configs_dir" ] || { echo "required directory missing: $$configs_dir" >&2; exit 1; }
	applied=0

	while IFS= read -r -d '' file; do
		case "$$file" in *.example.yaml|*.example.yml) continue ;; esac
		echo "Applying ConfigMap manifest: $$file"
		$(KUBECTL) apply -f "$$file"
		applied=$$((applied + 1))
	done < <(
		find "$$configs_dir" -type f \( -name '*.yaml' -o -name '*.yml' \) \
			! -name '*.example.yaml' ! -name '*.example.yml' -print0
	)

	if [ "$$applied" -eq 0 ]; then
		echo "no real ConfigMap manifests found in $$configs_dir" >&2
		exit 1
	fi

secrets-verify:
	@set -euo pipefail
	require_secret_keys() {
		namespace="$$1"
		name="$$2"
		shift 2

		if ! $(KUBECTL) -n "$$namespace" get secret "$$name" -o json |
			$(PYTHON) -c 'import json,sys; data=(json.load(sys.stdin).get("data") or {}); required=sys.argv[1:]; missing=[key for key in required if key not in data]; print("missing keys: "+", ".join(missing),file=sys.stderr) if missing else None; sys.exit(1 if missing else 0)' "$$@"; then
			echo "required Secret keys not verified: $$namespace/$$name" >&2
			return 1
		fi
	}

	require_secret_keys infra postgresql-secret \
		postgres-password \
		product-db-password \
		inventory-db-password \
		procurement-db-password \
		notification-db-password \
		supplier-db-password \
		keycloak-db-password
	require_secret_keys infra rabbitmq-secret password erlang-cookie
	require_secret_keys infra keycloak-secret admin-password database-password
	require_secret_keys infra jenkins-admin-secret jenkins-admin-user jenkins-admin-password
	require_secret_keys services services-secrets \
		PRODUCT_DB_PASSWORD \
		INVENTORY_DB_PASSWORD \
		PROCUREMENT_DB_PASSWORD \
		NOTIFICATION_DB_PASSWORD \
		SUPPLIER_DB_PASSWORD \
		RABBITMQ_USER \
		RABBITMQ_PASSWORD

	echo "Required Secrets and keys verified; no secret values shown."

keycloak-secrets-verify:
	@$(PYTHON) "$(VERIFY_SCRIPT)" keycloak-secrets

# ---------------------------------------------------------------------------
# Helm releases (single source of truth for infrastructure)
# ---------------------------------------------------------------------------

traefik:
	@$(HELM) upgrade --install traefik "$(K8S_DIR)/helm/traefik" \
		-n traefik -f "$(K8S_DIR)/helm/traefik/values-k8s.yaml" --wait --timeout 5m

traefik-wait:
	@$(KUBECTL) -n traefik rollout status deployment/traefik --timeout=5m

argocd:
	@$(HELM) upgrade --install argocd "$(K8S_DIR)/helm/argocd" \
		-n argocd -f "$(K8S_DIR)/helm/argocd/values.yaml" --wait --timeout 10m

argocd-wait:
	@$(KUBECTL) -n argocd rollout status deployment/argocd-server --timeout=10m
	@$(KUBECTL) -n argocd rollout status statefulset/argocd-application-controller --timeout=10m

argocd-application-wait:
	@if ! $(KUBECTL) -n argocd wait --for=jsonpath='{.status.sync.status}'=Synced \
		application/depi-gb --timeout=10m; then
		echo "Argo CD Application depi-gb did not reach Synced." >&2
		echo "Argo CD reads the pushed 'infra' branch; commit and push these manifests first." >&2
		exit 1
	fi

postgres:
	@$(HELM) upgrade --install postgresql "$(K8S_DIR)/helm/postgresql" \
		-n infra -f "$(K8S_DIR)/helm/postgresql/values-k8s.yaml" --wait --timeout 10m

postgres-wait:
	@set -euo pipefail
	end=$$((SECONDS + 300))
	$(KUBECTL) -n infra rollout status statefulset/postgresql --timeout=5m
	until $(KUBECTL) -n infra exec statefulset/postgresql -c postgresql -- \
		pg_isready -h postgresql -p 5432 -U postgres -d postgres >/dev/null 2>&1; do
		if [ "$$SECONDS" -ge "$$end" ]; then
			echo "PostgreSQL did not accept connections within 5 minutes" >&2
			exit 1
		fi
		sleep 2
	done
	echo "PostgreSQL is ready to accept connections."

# PostgreSQL provisioning is exclusively performed by this existing Ansible playbook.
postgres-provision:
	@cd "$(ANSIBLE_DIR)"
	$(ANSIBLE_PLAYBOOK) -i "$(ANSIBLE_INVENTORY)" playbooks/postgres.yml $(VAULT_ARGS)

postgres-provision-with-port-forward:
	@set -euo pipefail
	pf_pid=""

	cleanup() {
		rc=$$?
		trap - EXIT INT TERM HUP
		if [ -n "$$pf_pid" ]; then
			kill "$$pf_pid" 2>/dev/null || true
			wait "$$pf_pid" 2>/dev/null || true
		fi
		return "$$rc"
	}
	trap cleanup EXIT
	trap 'exit 130' INT
	trap 'exit 143' TERM
	trap 'exit 129' HUP

	port=5432
	if ! $(KUBECTL) -n infra get service postgresql \
		-o jsonpath='{.spec.ports[*].port}' | grep -qw 5432; then
		echo "PostgreSQL Service does not expose remote port 5432" >&2
		exit 1
	fi
	if ! $(PYTHON) -c \
		'import socket,sys; s=socket.socket(); s.bind(("127.0.0.1",int(sys.argv[1]))); s.close()' \
		"$$port"; then
		echo "local port $$port is already in use" >&2
		exit 1
	fi

	$(KUBECTL) -n infra port-forward svc/postgresql 5432:5432 </dev/null &
	pf_pid=$$!

	end=$$((SECONDS + 30))
	until $(PYTHON) -c \
		'import socket,sys; s=socket.create_connection(("127.0.0.1",int(sys.argv[1])),1); s.close()' \
		"$$port" 2>/dev/null; do
		if ! kill -0 "$$pf_pid" 2>/dev/null; then
			echo "PostgreSQL port-forward exited before readiness" >&2
			exit 1
		fi
		if [ "$$SECONDS" -ge "$$end" ]; then
			echo "PostgreSQL port-forward was not ready within 30 seconds" >&2
			exit 1
		fi
		sleep 1
	done

	$(MAKE) postgres-provision VAULT_ARGS="$(VAULT_ARGS)"

rabbitmq:
	@$(HELM) upgrade --install rabbitmq "$(K8S_DIR)/helm/rabbitmq" \
		-n infra -f "$(K8S_DIR)/helm/rabbitmq/values-k8s.yaml" --wait --timeout 10m

rabbitmq-wait:
	@set -euo pipefail
	$(KUBECTL) -n infra rollout status statefulset/rabbitmq --timeout=5m
	$(KUBECTL) -n infra exec statefulset/rabbitmq -c rabbitmq -- \
		rabbitmq-diagnostics -q check_running
	echo "RabbitMQ is ready."

keycloak:
	@$(HELM) upgrade --install keycloak "$(K8S_DIR)/helm/keycloak" \
		-n infra -f "$(K8S_DIR)/helm/keycloak/values-k8s.yaml" --wait --timeout 10m

keycloak-wait:
	@set -euo pipefail
	end=$$((SECONDS + 300))
	$(KUBECTL) -n infra rollout status statefulset/keycloak --timeout=5m
	$(KUBECTL) -n infra get service keycloak
	until [ -n "$$($(KUBECTL) -n infra get endpoints keycloak \
		-o jsonpath='{.subsets[*].addresses[*].ip}' 2>/dev/null)" ]; do
		if [ "$$SECONDS" -ge "$$end" ]; then
			echo "Keycloak service did not become ready within 5 minutes" >&2
			exit 1
		fi
		sleep 2
	done
	echo "Keycloak pod and service are ready."

keycloak-realm:
	@cd "$(ANSIBLE_DIR)"
	$(ANSIBLE_PLAYBOOK) -i "$(ANSIBLE_INVENTORY)" playbooks/keycloak.yml $(VAULT_ARGS) \
		-e keycloak_url="$(KEYCLOAK_URL)" \
		-e keycloak_sync_auth_env=false \
		-e keycloak_sync_kubernetes=true

keycloak-realm-with-port-forward:
	@set -euo pipefail
	pf_pid=""

	cleanup() {
		rc=$$?
		trap - EXIT INT TERM HUP
		if [ -n "$$pf_pid" ]; then
			kill "$$pf_pid" 2>/dev/null || true
			wait "$$pf_pid" 2>/dev/null || true
		fi
		return "$$rc"
	}
	trap cleanup EXIT
	trap 'exit 130' INT
	trap 'exit 143' TERM
	trap 'exit 129' HUP

	port=8080
	if ! $(KUBECTL) -n infra get service keycloak \
		-o jsonpath='{.spec.ports[*].port}' | grep -qw 80; then
		echo "Keycloak Service does not expose remote port 80" >&2
		exit 1
	fi
	if ! $(PYTHON) -c \
		'import socket,sys; s=socket.socket(); s.bind(("127.0.0.1",int(sys.argv[1]))); s.close()' \
		"$$port"; then
		echo "local port $$port is already in use" >&2
		exit 1
	fi

	$(KUBECTL) -n infra port-forward svc/keycloak 8080:80 </dev/null &
	pf_pid=$$!

	end=$$((SECONDS + 30))
	until $(PYTHON) -c \
		'import socket,sys; s=socket.create_connection(("127.0.0.1",int(sys.argv[1])),1); s.close()' \
		"$$port" 2>/dev/null; do
		if ! kill -0 "$$pf_pid" 2>/dev/null; then
			echo "Keycloak port-forward exited before readiness" >&2
			exit 1
		fi
		if [ "$$SECONDS" -ge "$$end" ]; then
			echo "Keycloak port-forward was not ready within 30 seconds" >&2
			exit 1
		fi
		sleep 1
	done

	$(MAKE) keycloak-realm \
		KEYCLOAK_URL="http://localhost:8080" \
		VAULT_ARGS="$(VAULT_ARGS)"

jenkins:
	@set -euo pipefail
	if ! $(KUBECTL) -n infra get secret jenkins-admin-secret >/dev/null 2>&1; then
		echo "missing secret: infra/jenkins-admin-secret" >&2
		exit 1
	fi
	$(HELM) upgrade --install jenkins "$(K8S_DIR)/helm/jenkins" \
		-n infra -f "$(K8S_DIR)/helm/jenkins/values-k8s.yaml" --wait --timeout 10m

jenkins-wait:
	@$(KUBECTL) -n infra rollout status statefulset/jenkins --timeout=10m

monitoring-deps:
	@$(HELM) dependency build "$(K8S_DIR)/helm/monitoring"

# The htpasswd payload is a credential. It is passed to Helm with --set-file
# and is never committed. Static checks render with a placeholder instead.
require-monitoring-auth:
	@if [ ! -f "$(MONITORING_BASIC_AUTH_FILE)" ]; then \
		echo "error: BasicAuth file not found: $(MONITORING_BASIC_AUTH_FILE)" >&2; \
		echo "create it once with: make monitoring-basic-auth" >&2; \
		echo "or set MONITORING_BASIC_AUTH_FILE=/path/to/htpasswd" >&2; \
		exit 1; \
	fi
	if [ ! -s "$(MONITORING_BASIC_AUTH_FILE)" ]; then \
		echo "error: BasicAuth file is empty: $(MONITORING_BASIC_AUTH_FILE)" >&2; \
		exit 1; \
	fi
	if [ ! -r "$(MONITORING_BASIC_AUTH_FILE)" ]; then \
		echo "error: BasicAuth file is not readable: $(MONITORING_BASIC_AUTH_FILE)" >&2; \
		exit 1; \
	fi

# Creates the git-ignored htpasswd file once. It never overwrites existing
# credentials; delete the file explicitly to rotate.
monitoring-basic-auth:
	@if [ -e "$(MONITORING_BASIC_AUTH_FILE)" ]; then \
		echo "BasicAuth file already exists: $(MONITORING_BASIC_AUTH_FILE)"; \
		echo "delete it explicitly to rotate credentials, then rerun this target."; \
		exit 0; \
	fi
	command -v htpasswd >/dev/null || { echo "error: htpasswd not found (install apache2-utils or httpd-tools)" >&2; exit 1; }
	mkdir -p "$(dir $(MONITORING_BASIC_AUTH_FILE))"
	umask 077
	htpasswd -nB "$(MONITORING_BASIC_AUTH_USER)" > "$(MONITORING_BASIC_AUTH_FILE)"
	chmod 600 "$(MONITORING_BASIC_AUTH_FILE)"
	echo "Wrote $(MONITORING_BASIC_AUTH_FILE) (mode 0600). Hashes only; never commit it."

monitoring: require-monitoring-auth monitoring-deps
	@$(HELM) upgrade --install "$(MONITORING_RELEASE)" "$(K8S_DIR)/helm/monitoring" \
		-n "$(MONITORING_NAMESPACE)" -f "$(K8S_DIR)/helm/monitoring/values-k8s.yaml" \
		--set-file basicAuth.users="$(MONITORING_BASIC_AUTH_FILE)" \
		--wait --timeout 10m

# ---------------------------------------------------------------------------
# Dependency guards for independent targets
# ---------------------------------------------------------------------------

# Read-only dependency guards. Each uses the verification script, which only
# reads cluster state and never changes it. A missing dependency fails the
# target with a non-zero exit instead of deploying against it.
require-traefik:
	@$(PYTHON) "$(VERIFY_SCRIPT)" traefik

require-postgres:
	@$(PYTHON) "$(VERIFY_SCRIPT)" db

require-rabbitmq:
	@$(PYTHON) "$(VERIFY_SCRIPT)" rabbitmq-ready

require-keycloak:
	@$(PYTHON) "$(VERIFY_SCRIPT)" keycloak-ready

# Fails when Keycloak is up but its generated client secrets were never synced.
require-keycloak-secrets:
	@$(PYTHON) "$(VERIFY_SCRIPT)" keycloak-secrets

# ---------------------------------------------------------------------------
# Leaf apply/wait targets (no recursive make, so they are safe to inspect)
# ---------------------------------------------------------------------------

apply-backend:
	@$(KUBECTL) apply -R -f "$(K8S_DIR)/k8s/services"

apply-gateway:
	@$(KUBECTL) apply -f "$(K8S_DIR)/k8s/gateway"

gateway-wait:
	@$(KUBECTL) -n services rollout status deployment/gateway --timeout=5m

apply-rabbitmq-ingress:
	@$(KUBECTL) apply -f "$(INGRESS_DIR)/rabbitmq"

apply-keycloak-ingress:
	@$(KUBECTL) apply -f "$(INGRESS_DIR)/keycloak"

apply-jenkins-ingress:
	@$(KUBECTL) apply -f "$(INGRESS_DIR)/jenkins"

apply-services-ingress:
	@$(KUBECTL) apply -f "$(INGRESS_DIR)/services"

apply-argocd-app:
	@$(KUBECTL) apply -f "$(ARGOCD_APP)"

apply-argocd-ingress:
	@$(KUBECTL) apply -f "$(INGRESS_DIR)/argocd"

# ---------------------------------------------------------------------------
# Component deployment targets
# ---------------------------------------------------------------------------

deploy-traefik: ensure-prep
	@$(MAKE) traefik
	@$(MAKE) traefik-wait
	@$(MAKE) verify-traefik

deploy-db: ensure-prep
	@$(MAKE) postgres
	@$(MAKE) postgres-wait
	@$(MAKE) postgres-provision-with-port-forward VAULT_ARGS="$(VAULT_ARGS)"
	@$(MAKE) verify-db

deploy-rabbitmq: ensure-prep require-traefik
	@$(MAKE) rabbitmq
	@$(MAKE) rabbitmq-wait
	@$(MAKE) apply-rabbitmq-ingress
	@$(MAKE) verify-rabbitmq

deploy-keycloak: ensure-prep require-traefik require-postgres
	@$(MAKE) keycloak
	@$(MAKE) keycloak-wait
	@$(MAKE) keycloak-realm-with-port-forward VAULT_ARGS="$(VAULT_ARGS)"
	@$(MAKE) keycloak-secrets-verify
	@$(MAKE) apply-keycloak-ingress
	@$(MAKE) verify-keycloak

deploy-platform: ensure-prep require-traefik require-postgres require-rabbitmq require-keycloak require-keycloak-secrets
	@$(MAKE) deploy-backend PREPARED=1
	@$(MAKE) deploy-gateway PREPARED=1
	@$(MAKE) deploy-frontend PREPARED=1
	@$(MAKE) deploy-ingress PREPARED=1
	@$(MAKE) verify-platform

deploy-backend: ensure-prep
	@$(MAKE) apply-backend
	@$(MAKE) apps-wait-backend

deploy-gateway: ensure-prep
	@$(MAKE) apply-gateway
	@$(MAKE) gateway-wait

# The dashboard ships inside the gateway image (gateway/Dockerfile builds from
# frontend/). There is no separate frontend Deployment to create.
deploy-frontend:
	@echo "Frontend: bundled into the gateway image; the gateway rollout is the frontend deployment."

deploy-ingress: ensure-prep require-traefik
	@$(MAKE) apply-services-ingress

deploy-monitoring: require-monitoring-auth ensure-prep require-traefik
	@$(MAKE) monitoring
	@$(MAKE) verify-monitoring

deploy-jenkins: ensure-prep require-traefik
	@$(MAKE) jenkins
	@$(MAKE) jenkins-wait
	@$(MAKE) apply-jenkins-ingress
	@$(MAKE) verify-jenkins

deploy-argocd: ensure-prep require-traefik
	@$(MAKE) argocd
	@$(MAKE) argocd-wait
	@$(MAKE) apply-argocd-app
	@$(MAKE) argocd-application-wait
	@$(MAKE) apply-argocd-ingress
	@$(MAKE) verify-argocd

# ---------------------------------------------------------------------------
# Top-level deployment order
# ---------------------------------------------------------------------------

# Deploys only what the application needs: preparation, ingress controller,
# database, RabbitMQ, Keycloak, then the platform (backend, gateway, frontend,
# Ingress). Jenkins, Argo CD, and monitoring are intentionally excluded.
deploy-all:
	@$(MAKE) prep
	@$(MAKE) deploy-traefik PREPARED=1
	@$(MAKE) deploy-db PREPARED=1 VAULT_ARGS="$(VAULT_ARGS)"
	@$(MAKE) deploy-rabbitmq PREPARED=1
	@$(MAKE) deploy-keycloak PREPARED=1 VAULT_ARGS="$(VAULT_ARGS)"
	@$(MAKE) deploy-platform PREPARED=1
	@$(MAKE) verify

apps-wait-backend:
	@set -euo pipefail
	for service in $(BACKEND_SERVICES); do
		$(KUBECTL) -n services rollout status deployment/"$$service" --timeout=5m
	done

# ---------------------------------------------------------------------------
# Verification (read-only)
# ---------------------------------------------------------------------------

verify: verify-traefik verify-db verify-rabbitmq verify-keycloak verify-platform

verify-traefik:
	@$(PYTHON) "$(VERIFY_SCRIPT)" traefik

verify-db:
	@$(PYTHON) "$(VERIFY_SCRIPT)" db

verify-rabbitmq:
	@$(PYTHON) "$(VERIFY_SCRIPT)" rabbitmq

verify-keycloak:
	@$(PYTHON) "$(VERIFY_SCRIPT)" keycloak

verify-platform:
	@$(PYTHON) "$(VERIFY_SCRIPT)" platform

verify-monitoring:
	@$(PYTHON) "$(VERIFY_SCRIPT)" monitoring

verify-jenkins:
	@$(PYTHON) "$(VERIFY_SCRIPT)" jenkins

verify-argocd:
	@$(PYTHON) "$(VERIFY_SCRIPT)" argocd
