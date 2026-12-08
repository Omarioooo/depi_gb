SHELL := /bin/bash
.ONESHELL:
.SHELLFLAGS := -euo pipefail -c
.DEFAULT_GOAL := check
.NOTPARALLEL:

MAKEFLAGS += --no-print-directory

KUBECTL ?= kubectl
HELM ?= helm
ANSIBLE_PLAYBOOK ?= ansible-playbook
ANSIBLE_GALAXY ?= ansible-galaxy
ANSIBLE_LINT ?= ansible-lint
PYTHON ?= python3

K8S_DIR ?= deploy/kubernetes
SECRETS_DIR ?= $(K8S_DIR)/resources/secrets
CONFIGS_DIR ?= $(K8S_DIR)/resources/configs
ARGOCD_APP ?= deploy/argocd/application.yaml
ANSIBLE_DIR ?= ansible
ANSIBLE_INVENTORY ?= inventory/development/inventory.ini
KEYCLOAK_URL ?= http://localhost:8080
VAULT_ARGS ?= --ask-vault-pass

REQUIRED_SECRET_MANIFESTS := \
	$(SECRETS_DIR)/postgresql-secret.yaml \
	$(SECRETS_DIR)/rabbitmq-secret.yaml \
	$(SECRETS_DIR)/keycloak-secret.yaml \
	$(SECRETS_DIR)/jenkins-admin-secret.yaml \
	$(SECRETS_DIR)/services-secrets.yaml

REQUIRED_NAMESPACES := argocd infra monitoring services traefik

K8S_SERVICES := \
	product-service \
	auth-service \
	supplier-service \
	inventory-service \
	reporting-service \
	procurement-service \
	notification-service \
	gateway

INFRA_DEPLOYMENTS := \
	traefik/traefik \
	argocd/argocd-applicationset-controller \
	argocd/argocd-repo-server \
	argocd/argocd-server \
	argocd/argocd-dex-server \
	argocd/argocd-redis

INFRA_STATEFULSETS := \
	infra/postgresql \
	infra/rabbitmq \
	infra/keycloak \
	infra/jenkins \
	argocd/argocd-application-controller

.PHONY: check check-tools check-helm check-ansible-lint check-kubernetes-source
.PHONY: preflight check-required-paths check-cluster-reachable
.PHONY: check-cluster check-cluster-secrets check-infra-secrets check-cluster-kubernetes check-secrets
.PHONY: namespaces secrets-apply secrets-check secrets-verify configs-apply
.PHONY: traefik argocd postgres postgres-config postgres-provision postgres-provision-with-port-forward postgres-wait
.PHONY: rabbitmq rabbitmq-wait keycloak keycloak-wait keycloak-realm keycloak-realm-with-port-forward
.PHONY: keycloak-secrets-sync keycloak-port-forward keycloak-secrets-verify
.PHONY: apps-restart-if-present jenkins monitoring monitoring-deps
.PHONY: infra apps apps-wait apps-sync
.PHONY: deploy-infra deploy-app deploy-all verify

check: check-helm check-kubernetes-source

check-tools:
	@set -euo pipefail
	kubectl_command="$(KUBECTL)"
	helm_command="$(HELM)"
	ansible_playbook="$(ANSIBLE_PLAYBOOK)"
	ansible_galaxy="$(ANSIBLE_GALAXY)"
	ansible_lint="$(ANSIBLE_LINT)"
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
	check_tool "$$ansible_lint" ansible-lint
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
	charts=(traefik argocd postgresql rabbitmq keycloak jenkins)
	for chart in "$${charts[@]}"; do
		if [ "$$chart" = argocd ]; then values="values.yaml"; else values="values-k8s.yaml"; fi
		$(HELM) lint "$(K8S_DIR)/helm/$$chart" -f "$(K8S_DIR)/helm/$$chart/$$values"
	done
	$(HELM) template traefik "$(K8S_DIR)/helm/traefik" -n traefik -f "$(K8S_DIR)/helm/traefik/values-k8s.yaml" >/dev/null
	$(HELM) template argocd "$(K8S_DIR)/helm/argocd" -n argocd -f "$(K8S_DIR)/helm/argocd/values.yaml" >/dev/null
	$(HELM) template postgresql "$(K8S_DIR)/helm/postgresql" -n infra -f "$(K8S_DIR)/helm/postgresql/values-k8s.yaml" >/dev/null
	$(HELM) template rabbitmq "$(K8S_DIR)/helm/rabbitmq" -n infra -f "$(K8S_DIR)/helm/rabbitmq/values-k8s.yaml" >/dev/null
	$(HELM) template keycloak "$(K8S_DIR)/helm/keycloak" -n infra -f "$(K8S_DIR)/helm/keycloak/values-k8s.yaml" >/dev/null
	$(HELM) template jenkins "$(K8S_DIR)/helm/jenkins" -n infra -f "$(K8S_DIR)/helm/jenkins/values-k8s.yaml" >/dev/null

check-ansible-lint:
	@cd "$(ANSIBLE_DIR)"
	$(ANSIBLE_LINT) roles inventory

check-kubernetes-source:
	$(PYTHON) scripts/check-kubernetes-source.py "$(K8S_DIR)" "$(ARGOCD_APP)"

preflight:
	$(MAKE) check-tools
	$(MAKE) check-required-paths
	$(MAKE) check
	$(MAKE) check-cluster-reachable

check-required-paths:
	@set -euo pipefail
	fail() { echo "ERROR: $$*" >&2; exit 1; }
	need_file() { [ -f "$$1" ] || fail "required file missing: $$1"; }
	need_dir() { [ -d "$$1" ] || fail "required directory missing: $$1"; }

	k8s="$(K8S_DIR)"
	need_dir "$$k8s/k8s"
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
	need_dir "$$k8s/resources/namespaces"
	need_dir "$(SECRETS_DIR)"
	need_dir "$(CONFIGS_DIR)"
	need_dir "$$k8s/resources/ingress"
	need_file "$(ARGOCD_APP)"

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

check-cluster-reachable:
	@$(KUBECTL) cluster-info >/dev/null
	@echo "Kubernetes cluster is reachable."

check-cluster: check-cluster-kubernetes check-cluster-secrets

check-cluster-kubernetes:
	@set -euo pipefail
	k8s="$(K8S_DIR)"

	apply_real_yaml_dir_dry_run() {
		directory="$$1"
		while IFS= read -r -d '' file; do
			case "$$file" in *.example.yaml|*.example.yml) continue ;; esac
			$(KUBECTL) apply --dry-run=server -f "$$file"
		done < <(
			find "$$directory" -type f \( -name '*.yaml' -o -name '*.yml' \) \
				! -name '*.example.yaml' ! -name '*.example.yml' -print0
		)
	}

	apply_real_yaml_dir_dry_run "$$k8s/k8s/gateway"
	apply_real_yaml_dir_dry_run "$$k8s/k8s/services"
	apply_real_yaml_dir_dry_run "$$k8s/resources/namespaces"
	apply_real_yaml_dir_dry_run "$(CONFIGS_DIR)"
	apply_real_yaml_dir_dry_run "$$k8s/resources/ingress"
	$(KUBECTL) apply --dry-run=server -f "$(ARGOCD_APP)"

check-cluster-secrets check-secrets:
	@KUBECTL="$(KUBECTL)" bash scripts/check-kubernetes-secrets.sh full

check-infra-secrets:
	@KUBECTL="$(KUBECTL)" bash scripts/check-kubernetes-secrets.sh infra

keycloak-secrets-verify:
	@set -euo pipefail
	for key in KEYCLOAK_CLIENT_SECRET KEYCLOAK_ADMIN_CLIENT_SECRET; do
		if ! $(KUBECTL) -n services get secret services-secrets \
			-o "jsonpath={.data.$$key}" | grep -q .; then
			echo "missing or empty key: services/services-secrets.$$key" >&2
			exit 1
		fi
	done
	echo "Keycloak generated client-secret keys are present; no secret values shown."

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
		RABBITMQ_PASSWORD \
		KEYCLOAK_CLIENT_SECRET \
		KEYCLOAK_ADMIN_CLIENT_SECRET

	echo "Required Secrets and keys verified; no secret values shown."


secrets-check: check-cluster-secrets

traefik:
	@$(HELM) upgrade --install traefik "$(K8S_DIR)/helm/traefik" \
		-n traefik -f "$(K8S_DIR)/helm/traefik/values-k8s.yaml" --wait

argocd:
	@$(HELM) upgrade --install argocd "$(K8S_DIR)/helm/argocd" \
		-n argocd -f "$(K8S_DIR)/helm/argocd/values.yaml" --wait

postgres:
	@$(HELM) upgrade --install postgresql "$(K8S_DIR)/helm/postgresql" \
		-n infra -f "$(K8S_DIR)/helm/postgresql/values-k8s.yaml" --wait

postgres-config:
	@$(KUBECTL) apply -f "$(K8S_DIR)/resources/configs/infra-configmap.yaml"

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
	@set -euo pipefail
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
		-n infra -f "$(K8S_DIR)/helm/rabbitmq/values-k8s.yaml" --wait

rabbitmq-wait:
	@set -euo pipefail
	$(KUBECTL) -n infra rollout status statefulset/rabbitmq --timeout=5m
	$(KUBECTL) -n infra exec statefulset/rabbitmq -c rabbitmq -- \
		rabbitmq-diagnostics -q check_running
	echo "RabbitMQ is ready."

keycloak:
	@$(HELM) upgrade --install keycloak "$(K8S_DIR)/helm/keycloak" \
		-n infra -f "$(K8S_DIR)/helm/keycloak/values-k8s.yaml" --wait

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
	@set -euo pipefail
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

keycloak-secrets-sync:
	@$(MAKE) keycloak-realm-with-port-forward VAULT_ARGS="$(VAULT_ARGS)"

keycloak-port-forward:
	@$(KUBECTL) -n infra port-forward svc/keycloak 8080:80

apps-restart-if-present:
	@set -euo pipefail
	if $(KUBECTL) -n services get deployment auth-service >/dev/null 2>&1; then
		$(KUBECTL) -n services rollout restart deployment/auth-service
		$(KUBECTL) -n services rollout status deployment/auth-service --timeout=5m
	fi

jenkins:
	@set -euo pipefail
	if ! $(KUBECTL) -n infra get secret jenkins-admin-secret >/dev/null 2>&1; then
		echo "missing secret: infra/jenkins-admin-secret" >&2
		exit 1
	fi
	$(HELM) upgrade --install jenkins "$(K8S_DIR)/helm/jenkins" \
		-n infra -f "$(K8S_DIR)/helm/jenkins/values-k8s.yaml" --wait

monitoring-deps:
	@$(HELM) dependency build "$(K8S_DIR)/helm/monitoring"

monitoring: monitoring-deps
	@$(HELM) upgrade --install depi-monitoring "$(K8S_DIR)/helm/monitoring" \
		-n monitoring -f "$(K8S_DIR)/helm/monitoring/values-k8s.yaml" --wait --timeout 10m

infra:
	@$(MAKE) deploy-infra

apps: namespaces
	@$(KUBECTL) apply -f "$(ARGOCD_APP)"

apps-wait:
	@set -euo pipefail

	wait_resource() {
		kind="$$1"
		namespace="$$2"
		name="$$3"
		timeout="$${4:-5m}"
		resource="$$kind/$$name"
		wait_seconds=300
		end=$$((SECONDS + wait_seconds))

		while ! $(KUBECTL) -n "$$namespace" get "$$kind" "$$name" >/dev/null 2>&1; do
			if [ "$$SECONDS" -ge "$$end" ]; then
				echo "resource was not created within 5 minutes: $$namespace/$$resource" >&2
				return 1
			fi
			sleep 2
		done

		$(KUBECTL) -n "$$namespace" rollout status "$$resource" --timeout="$$timeout"
	}

	for service in $(K8S_SERVICES); do
		wait_resource deployment services "$$service"
	done

	for item in $(INFRA_DEPLOYMENTS); do
		namespace="$${item%%/*}"
		name="$${item#*/}"
		wait_resource deployment "$$namespace" "$$name"
	done

	for item in $(INFRA_STATEFULSETS); do
		namespace="$${item%%/*}"
		name="$${item#*/}"
		wait_resource statefulset "$$namespace" "$$name"
	done

	echo "All required Deployments and StatefulSets are ready."

apps-sync:
	@set -euo pipefail
	if command -v argocd >/dev/null; then
		argocd app sync depi-gb
		argocd app wait depi-gb --health --sync
	else
		echo "argocd CLI not installed; automated GitOps sync remains available, no direct sync performed." >&2
		exit 1
	fi

deploy-infra:
	$(MAKE) preflight
	$(MAKE) namespaces
	$(MAKE) secrets-apply
	$(MAKE) configs-apply
	$(MAKE) secrets-verify
	$(MAKE) traefik
	$(MAKE) postgres
	$(MAKE) postgres-wait
	$(MAKE) postgres-provision-with-port-forward VAULT_ARGS="$(VAULT_ARGS)"
	$(MAKE) rabbitmq
	$(MAKE) rabbitmq-wait
	$(MAKE) keycloak
	$(MAKE) keycloak-wait
	$(MAKE) keycloak-realm-with-port-forward VAULT_ARGS="$(VAULT_ARGS)"
	$(MAKE) keycloak-secrets-verify
	$(MAKE) jenkins
	$(MAKE) argocd
	$(MAKE) monitoring

deploy-app:
	$(MAKE) apps
	$(MAKE) check-cluster-secrets
	$(MAKE) apps-wait
	$(MAKE) apps-restart-if-present

deploy-all:
	$(MAKE) deploy-infra VAULT_ARGS="$(VAULT_ARGS)"
	$(MAKE) deploy-app
	$(MAKE) verify

verify:
	@set -euo pipefail
	$(MAKE) check-kubernetes-source
	$(MAKE) check-cluster-kubernetes
	$(KUBECTL) wait --for=condition=Ready nodes --all --timeout=5m

	for namespace in $(REQUIRED_NAMESPACES); do
		$(KUBECTL) get namespace "$$namespace" >/dev/null
		echo "Namespace ready: $$namespace"
	done

	$(MAKE) secrets-verify
	$(MAKE) check-cluster-secrets
	$(KUBECTL) get sc standard

	$(MAKE) postgres-wait
	$(MAKE) rabbitmq-wait
	$(MAKE) keycloak-wait
	$(MAKE) keycloak-secrets-verify

	$(KUBECTL) -n traefik rollout status deployment/traefik --timeout=5m
	$(KUBECTL) -n traefik get service traefik
	$(MAKE) apps-wait

	$(KUBECTL) -n services exec deployment/gateway -- \
		wget -qO- http://127.0.0.1:8080/health >/dev/null
	echo "Gateway health endpoint is healthy."

	$(KUBECTL) -n services get ingress gateway
	$(KUBECTL) -n infra get ingress keycloak
	$(KUBECTL) -n infra get ingress rabbitmq
	$(KUBECTL) -n infra get ingress jenkins
	$(KUBECTL) -n argocd get ingress argocd

	$(KUBECTL) -n argocd wait --for=jsonpath='{.status.sync.status}'=Synced \
		application/depi-gb --timeout=5m
	$(KUBECTL) -n argocd wait --for=jsonpath='{.status.health.status}'=Healthy \
		application/depi-gb --timeout=5m

	echo "All required checks passed; deployment is fully operational."
