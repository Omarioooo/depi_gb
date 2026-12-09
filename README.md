# DEPI-GB Smart Inventory Management System

A microservice-based inventory system: a React dashboard, an nginx gateway, seven backend services
(six .NET 10, one Spring Boot), Keycloak for sign-in, RabbitMQ for events, and PostgreSQL with one
database per service. It runs locally with Docker Compose or on Kubernetes (Helm, Argo CD, Jenkins,
Prometheus and Grafana), and a Terraform stack describes an AWS EKS cluster.

This file is the entry point for the whole repository. Everything below was written from the files in
this checkout (branch `infra`, see [Git](#2-git-repository-and-workflow)). Where files disagree with each
other, that is called out in [Known issues](#14-known-issues-and-inconsistencies) instead of being hidden.

## Table of contents

1. [Project overview](#1-project-overview)
2. [Git repository and workflow](#2-git-repository-and-workflow)
3. [Architecture](#3-architecture)
4. [Prerequisites and installation](#4-prerequisites-and-installation)
5. [Configuration and secrets](#5-configuration-and-secrets)
6. [Deployment guide (Kubernetes)](#6-deployment-guide-kubernetes)
7. [Running with Docker Compose](#7-running-with-docker-compose)
8. [Database seed data](#8-database-seed-data)
9. [Authentication and users](#9-authentication-and-users)
10. [CI/CD and GitOps](#10-cicd-and-gitops)
11. [Monitoring and alerting](#11-monitoring-and-alerting)
12. [AWS with Terraform](#12-aws-with-terraform)
13. [Operations and troubleshooting](#13-operations-and-troubleshooting)
14. [Known issues and inconsistencies](#14-known-issues-and-inconsistencies)
15. [Repository map and further reading](#15-repository-map-and-further-reading)

---

## 1. Project overview

### Purpose

Track products, stock levels and locations, suppliers and purchase orders, raise low-stock alerts, and
produce reports. Users sign in through Keycloak and get one of two roles (`manager`, `staff`).

### Services

| Service | Owns | Database | Stack |
| --- | --- | --- | --- |
| `auth-service` (`backend/services/KeycloakAuthService`) | Nothing; wraps Keycloak sign-in and user admin | none (Keycloak's own `keycloak_db`) | .NET 10 |
| `product-service` | Products | `product_db` | .NET 10, EF Core, Npgsql |
| `inventory-service` | Stock, locations, movements, outbox | `inventory_db` | .NET 10 |
| `supplier-service` | Suppliers, supplier-product links | `supplier_db` | .NET 10 |
| `procurement-service` | Purchase orders, goods receipts | `procurement_db` | Spring Boot (Java 21, Gradle, Flyway migration in `src/main/resources/db/migration`) |
| `notification-service` | Low-stock alerts | `notification_db` | .NET 10 |
| `reporting-service` | Nothing; builds reports and CSV exports on request | none | .NET 10 |
| `gateway` | Serves the dashboard and routes `/api/*` | none | nginx (`gateway/nginx.conf`) |
| frontend (`frontend/`) | The dashboard UI | none | React 19, TypeScript 5.8, Vite 6, React Router 7 |

Every service listens on port 8080 and exposes `/health` (the Kubernetes probes use it). The .NET
services also expose `/metrics` for Prometheus.

### Infrastructure components

| Component | Responsibility | Where it is defined |
| --- | --- | --- |
| Traefik | Ingress controller; the only entry into the cluster | `deploy/kubernetes/helm/traefik` |
| PostgreSQL | One server, one database and one login role per service | `deploy/kubernetes/helm/postgresql` |
| RabbitMQ | Event bus (inventory publishes, notification consumes) | `deploy/kubernetes/helm/rabbitmq` |
| Keycloak | Identity provider, realm `inventory-realm` | `deploy/kubernetes/helm/keycloak` + Ansible role |
| Argo CD | Continuous delivery of the application manifests | `deploy/kubernetes/helm/argocd`, `deploy/argocd/application.yaml` |
| Jenkins | Builds images and updates image tags in Git | `deploy/kubernetes/helm/jenkins`, `ci/Jenkinsfile` |
| Prometheus, Grafana, Alertmanager | Metrics, dashboards, alerts | `deploy/kubernetes/helm/monitoring` |
| Ansible | Creates databases/roles and the Keycloak realm, clients, roles and users | `ansible/` |
| Terraform | AWS VPC and EKS (not used by the local cluster) | `terraform/` |

### Technology summary

.NET 10 / ASP.NET Core minimal APIs, Spring Boot 3 on Java 21, React 19, PostgreSQL, RabbitMQ,
Keycloak 26, nginx, Docker, Kubernetes (kind for local), Helm, Argo CD, Jenkins with Kaniko, kube-prometheus-stack,
Ansible, Terraform, GNU Make.

---

## 2. Git repository and workflow

- **Remote:** `origin` = `https://github.com/Omarioooo/depi_gb`.
- **Contributors (by commit count):** `omariooo` 77, `Mohamed Ahmed Shal` 45, `Amr` 4, `Muhammed Hany` 3,
  and the `jenkins` user (automated image-tag commits).

### Branches found

| Branch | What the history shows |
| --- | --- |
| `infra` | The branch this README describes. Work is merged into it by pull request (`Merge pull request #14/#15/#16`). The Argo CD `Application` and `deploy/kubernetes/README.md` track it. |
| `backup-shal` | Mohamed's working branch. Merged into and out of `infra` several times. The Jenkins job and `ci/Jenkinsfile` currently point at this branch (see [Known issues](#14-known-issues-and-inconsistencies)). |
| `final`, `vlast-infra`, `v2-infra`, `potential-general-backup` | Feature or backup branches. `vlast-infra` and `final` were merged into `infra` by PR #15 and #16. |
| `main` | A single "first commit". It does **not** contain `deploy/`, `ci/` or the Makefile. Do not point Argo CD at it. |

There are no tags.

### Conventions that actually exist

- Changes reach `infra` through pull requests from topic branches (`Omarioooo/<branch>`), plus some
  direct merges of `origin/infra` into local branches.
- Jenkins commits image-tag changes with the message `Deploy <service> at <hash> [skip ci]`; the
  `[skip ci]` marker stops the pipeline from building its own commit.
- There is no commit-message style guide, no branch protection config and no `CONTRIBUTING.md` in the
  repository, so none is described here.

### Clone and check out

```bash
git clone https://github.com/Omarioooo/depi_gb.git
cd depi_gb
git checkout infra
```

`ansible/collections/` holds vendored Ansible collections (a large part of the tracked files). It is not
project code.

---

## 3. Architecture

### Application

```mermaid
flowchart LR
  user([Browser]) -->|HTTP| ingress[Traefik Ingress<br/>app.local]
  ingress --> gw[gateway<br/>nginx + dashboard]
  gw -->|/api/products| product[product-service]
  gw -->|/api/inventory| inventory[inventory-service]
  gw -->|/api/suppliers| supplier[supplier-service]
  gw -->|/api/purchase-orders| procurement[procurement-service]
  gw -->|/api/reports| reporting[reporting-service]
  gw -->|/api/alerts| notification[notification-service]
  gw -->|/api/auth, password, admin, roles, users| auth[auth-service]
  auth --> kc[(Keycloak)]
  inventory -->|HTTP| product
  reporting -->|HTTP| product & inventory
  inventory -->|outbox publisher| rmq{{RabbitMQ}}
  rmq -->|event consumer| notification
  product --> pg[(PostgreSQL)]
  inventory --> pg
  supplier --> pg
  procurement --> pg
  notification --> pg
  kc --> pg
```

The route map is the `map $uri $api_service` block in `gateway/nginx.conf`. Unmatched `/api/` paths
return a JSON 404. The gateway also rate-limits `/api` per client IP, limits request bodies to 1 MB, and
turns upstream failures into JSON errors. Services validate the Keycloak JWT themselves (roles from the
`realm_access.roles` claim, see [section 9](#9-authentication-and-users)).

> Service-to-service HTTP calls were read from each service's `Program.cs`: inventory calls product, and
> reporting calls product and inventory (`Services:Product`, `Services:Inventory`).

### Kubernetes

| Namespace | Contents |
| --- | --- |
| `services` | The seven application Deployments and Services plus `gateway`; the gateway Ingress |
| `infra` | PostgreSQL, RabbitMQ, Keycloak, Jenkins (and their Ingresses) |
| `argocd` | Argo CD |
| `monitoring` | Prometheus, Grafana, Alertmanager |
| `traefik` | Traefik |

Application Deployments are one replica each, image `mmshalll/depi-gb:<service>-<commit hash>` from Docker
Hub, with `/health` probes.

### Traffic flow

1. The browser requests `http://app.local` (a name you map to the cluster, see [section 4](#4-prerequisites-and-installation)).
2. Traefik matches the Ingress `gateway` in namespace `services` and forwards to `gateway:8080`.
3. nginx serves the dashboard for `/` and `/assets/`, and proxies `/api/<prefix>` to the matching service
   (`<service>.services.svc.cluster.local`, port 8080).
4. The API call carries a Keycloak access token; the service checks it and the role policy.

Keycloak, RabbitMQ, Jenkins, Argo CD, Grafana, Prometheus and Alertmanager have their own hosts routed
by Traefik; PostgreSQL (5432) and AMQP (5672) are never exposed.

### GitOps and CI/CD flow

```mermaid
flowchart LR
  dev[Developer push] --> git[(GitHub)]
  git -->|poll every 5 min| jenkins[Jenkins]
  jenkins --> plan{Changed services?}
  plan -->|yes| test[Test] --> build[Kaniko build and push<br/>Docker Hub]
  build --> tags[Commit new image tags<br/>to deploy/kubernetes/k8s]
  tags --> git
  git -->|tracked paths| argo[Argo CD]
  argo -->|sync| cluster[(Cluster: services namespace)]
```

Details are in [section 10](#10-cicd-and-gitops).

### Monitoring and alerting flow

```mermaid
flowchart LR
  svc[Services /metrics] --> prom[Prometheus]
  ksm[kube-state-metrics / node metrics] --> prom
  prom --> graf[Grafana dashboard]
  prom --> rules[Alert rules] --> am[Alertmanager] --> tg[Telegram]
```

---

## 4. Prerequisites and installation

**Verified platform:** the repository was developed on Windows 10 with Docker Desktop and kind. The
Makefile uses `bash` (`SHELL := /bin/bash`), so run `make` from WSL, Git Bash or Linux. Ansible's control
node cannot run on native Windows (use WSL, Linux, or the Docker image approach below).

> **Minikube and mkcert are not used.** Nothing in the Makefile, scripts, manifests or charts references them.
> The local cluster is **kind** (`deploy/kind/kind-config.yaml`). TLS is not enabled on the local routes
> (see [TLS](#tls)).

### Mandatory

| Tool | Version / note |
| --- | --- |
| Docker (Desktop or Engine) | Runs kind and Compose. Give it at least about 8 GB RAM for the full Kubernetes stack |
| kind | Any recent release; creates the local cluster. The node ran Kubernetes 1.37 in testing; the Traefik chart needs 1.30+ |
| kubectl | Matching the cluster |
| Helm | 3 or 4 |
| GNU Make and bash | The deployment targets are Makefile-driven |
| Python 3 with PyYAML | Required by `make check-tools` and the verify/check scripts |
| Ansible | `ansible-playbook`, `ansible-galaxy`, plus collections from `ansible/collections/requirements.yml` (`community.postgresql` 5.1.3, `middleware_automation.keycloak` 3.0.0) and a Python PostgreSQL driver (`psycopg2` or `psycopg` 3) on the controller |
| Ansible Vault password | You need it to run the database and Keycloak playbooks (`ansible/vault/*.yml` are encrypted) |

### Optional

| Tool | Used for |
| --- | --- |
| `ansible-lint` | `make check-ansible-lint` |
| Terraform 1.5+ and AWS CLI | The AWS stack in `terraform/` |
| .NET SDK 10, JDK 21, Node.js (for the `frontend/` Vite build) | Building and testing outside containers |
| `htpasswd`-capable tooling | `make monitoring-basic-auth` writes the monitoring BasicAuth file |

### Create the local cluster

```bash
kind create cluster --config deploy/kind/kind-config.yaml
kubectl get nodes
```

The config publishes host ports 80 and 443 (on `127.0.0.1`) to the node ports 30080 and 30443, which
Traefik uses (`deploy/kubernetes/helm/traefik/values-k8s.yaml`). Without it the cluster is only reachable
with `kubectl port-forward`.

The default StorageClass must be named `standard` (kind provides it). PostgreSQL, RabbitMQ and Jenkins use it.

### Host names

The committed Ingress hosts on this branch are:

| Host | Service |
| --- | --- |
| `app.local` | Dashboard and API (gateway) |
| `keycloak.local`, `rabbitmq.local`, `jenkins.local` | Infrastructure UIs |
| `grafana.local`, `prometheus.local`, `alertmanager.local` | Monitoring UIs |
| `argocd.localhost` | Argo CD |

Add the `.local` names to your hosts file, pointing at `127.0.0.1` for kind
(`C:\Windows\System32\drivers\etc\hosts` or `/etc/hosts`):

```text
127.0.0.1 app.local keycloak.local rabbitmq.local jenkins.local grafana.local prometheus.local alertmanager.local
```

`*.localhost` names resolve to `127.0.0.1` in browsers without a hosts entry. A few files still mix the two
styles (see [Known issues](#14-known-issues-and-inconsistencies)). The domain used by Ansible is
`kubernetes_domain: local` in `ansible/inventory/development/group_vars/all.yml`.

### Ansible control node

Native Windows cannot be an Ansible control node. Use WSL or Linux, or run Ansible in a container that
has the Ansible and Python PostgreSQL packages. From `ansible/`:

```bash
ansible-galaxy collection install -r collections/requirements.yml
python3 -m pip install "psycopg[binary]"
```

### TLS

No certificate or resolver is committed and the routes are plain HTTP. `values-k8s.yaml` for Traefik
references a default TLS store secret named `traefik-local-tls`; the repository has only a template for it
(`deploy/kubernetes/resources/secrets/traefik-local-tls.example.yaml` with placeholder values). Without a
real Secret Traefik falls back to its built-in self-signed certificate. For anything beyond a local
cluster, add cert-manager or a real certificate and `tls:` blocks to the Ingress objects
(`deploy/kubernetes/resources/ingress/README.md`).

---

## 5. Configuration and secrets

### Where configuration lives

| File or folder | Purpose |
| --- | --- |
| `.env.example` | Template for Docker Compose; copy to `.env` (git-ignored) |
| `deploy/kubernetes/resources/environments/local.yaml` | Host names and scheme for the local environment |
| `deploy/kubernetes/resources/configs/infra-configmap.yaml` | ConfigMap `infra-configmap` (database/role names, hosts) |
| `deploy/kubernetes/resources/configs/services-configmap.yaml` | ConfigMap `services-configmap` (service URLs, `KEYCLOAK_ISSUER`, RabbitMQ host) |
| `deploy/kubernetes/resources/namespaces/` | The five namespaces |
| `deploy/kubernetes/helm/<chart>/values-k8s.yaml` | Project overrides for each chart. `values.yaml` next to it is the unmodified upstream default; do not copy defaults into the override |
| `ansible/inventory/<env>/group_vars/` | Ansible variables (`development`, `production`) |
| `ansible/vault/database.yml`, `keycloak.yml` | Encrypted credentials for the playbooks |
| `gateway/nginx.conf` | Gateway routing and limits |

### Secrets

Real secret files are git-ignored (`.gitignore` ignores `.env`, `.env.*` and the real secret manifests). Create them from
the `*.example.yaml` templates in `deploy/kubernetes/resources/secrets/`:

| Secret | Namespace | Template | Keys |
| --- | --- | --- | --- |
| `postgresql-secret` | `infra` | `postgresql-secret.example.yaml` | `postgres-password`, one `<service>-db-password` per database |
| `rabbitmq-secret` | `infra` | `rabbitmq-secret.example.yaml` | `password`, `erlang-cookie` |
| `keycloak-secret` | `infra` | `keycloak-secret.example.yaml` | `admin-password`, `database-password` |
| `jenkins-admin-secret` | `infra` | `jenkins-admin-secret.example.yaml` | `jenkins-admin-user`, `jenkins-admin-password` |
| `services-secrets` | `services` | `services-secrets.example.yaml` | Per-service DB passwords, `RABBITMQ_USER`, `RABBITMQ_PASSWORD` |
| `keycloak-client-secrets` | `services` | none (generated) | `KEYCLOAK_CLIENT_SECRET`, `KEYCLOAK_ADMIN_CLIENT_SECRET`; written by the Ansible `keycloak` role. Never create it by hand |
| `dockerhub-credentials` | `infra` | `dockerhub-credentials.example.yaml` | Docker Hub login for Kaniko (`auth` = base64 of `user:token`) |
| `jenkins-github-secret` | `infra` | `jenkins-github-secret.example.yaml` | GitHub user and token with write access (Jenkins pushes tags) |
| `alertmanager-telegram-secret` | `monitoring` | `alertmanager-telegram-secret.example.yaml` | `bot-token`, `chat-id` |
| `traefik-local-tls` | `traefik` | `traefik-local-tls.example.yaml` | `tls.crt`, `tls.key` (optional) |

Rules that matter:

- A database password must be identical in `postgresql-secret`, `services-secrets` and the Ansible Vault
  (`vault_<service>_db_password`). Kubernetes Secrets cannot be read across namespaces, so keep them in step
  by hand. The pairing table is in `deploy/kubernetes/README.md`.
- Keycloak admin password: `keycloak-secret.admin-password` = `vault_keycloak_admin_password`.
- Create or edit Vault files with `ansible-vault create|edit vault/database.yml` (and `keycloak.yml`).
  Never commit a plaintext copy or a vault password file.
- `scripts/check-kubernetes-secrets.sh` checks Secret and key names (it never prints values).

**Never commit:** `.env` and `.env.*` (except `.env.example`), any real Secret manifest, `*.htpasswd`
(monitoring BasicAuth), Terraform `terraform.tfvars`, `backend.hcl`, state files and keys, tokens, bot tokens and
Vault passwords. Generate secrets with a password manager or `openssl rand -base64 24`, and never paste real values
into documentation or chat.

Keycloak access, in Compose, is configured with `KEYCLOAK_ADMIN_USERNAME` and `KEYCLOAK_ADMIN_PASSWORD`; the
realm-related variables (`KEYCLOAK_REALM`, `KEYCLOAK_CLIENT_ID`, `KEYCLOAK_CLIENT_SECRET`,
`KEYCLOAK_ADMIN_CLIENT_ID`, `KEYCLOAK_ADMIN_CLIENT_SECRET`, `KEYCLOAK_AUDIENCE`, `KEYCLOAK_PUBLIC_URL`) are
listed in `.env.example`.

---

## 6. Deployment guide (Kubernetes)

The Makefile is the supported way to deploy. It encodes the dependency order, is idempotent, and applies the
application manifests directly (Argo CD is optional).

### Step by step

1. **Clone and check out** the branch ([section 2](#2-git-repository-and-workflow)).
2. **Create the cluster** with kind ([section 4](#4-prerequisites-and-installation)) and add the host names.
3. **Create the secrets.** Copy each template under `deploy/kubernetes/resources/secrets/` to the same name
   without `.example`, fill in real values, and keep the pairing rules above. `make prep` applies them.
4. **Fill in the Ansible Vault** (`ansible/vault/database.yml`, `keycloak.yml`) with the matching
   passwords, and have the Vault password ready (the Makefile passes `--ask-vault-pass` by default, `VAULT_ARGS`).
5. **Check tools and manifests** (no cluster changes):
   ```bash
   make check-tools
   make check             # helm lint/template for all charts, YAML, Ansible syntax
   make check-manifests   # kubectl client-side validation
   ```
6. **Deploy everything the application needs:**
   ```bash
   make deploy-all
   ```
   This is exactly: `make prep`, `deploy-traefik`, `deploy-db`, `deploy-rabbitmq`, `deploy-keycloak`,
   `deploy-platform`, then `make verify`. In order:

   | Target | What it does |
   | --- | --- |
   | `make prep` | Namespaces, Secrets, ConfigMaps, preflight checks |
   | `make deploy-traefik` | Traefik Helm release and IngressClass |
   | `make deploy-db` | PostgreSQL Helm release, then the Ansible `postgres` role (via a temporary port-forward) creates databases and roles |
   | `make deploy-rabbitmq` | RabbitMQ and its management Ingress |
   | `make deploy-keycloak` | Keycloak, then the Ansible `keycloak` role creates `inventory-realm`, clients, roles, and writes `keycloak-client-secrets` |
   | `make deploy-platform` | Backend services, gateway/frontend, application Ingress (`deploy-backend`, `deploy-gateway`, `deploy-frontend`, `deploy-ingress`) |

7. **Optional components** (never part of `deploy-all`):
   ```bash
   make deploy-jenkins                 # Jenkins + Ingress
   make deploy-argocd                  # Argo CD + Application + Ingress
   make monitoring-basic-auth          # once: creates the git-ignored htpasswd file (asks for a password)
   make deploy-monitoring              # Prometheus, Grafana, Alertmanager
   ```
8. **Verify:**
   ```bash
   make verify              # Traefik, DB, RabbitMQ, Keycloak, platform
   make verify-jenkins      # explicit, optional
   make verify-argocd
   make verify-monitoring
   ```
   `scripts/verify-deployment.py` performs the checks (ready replicas, endpoints, gateway `/health`, dashboard,
   Ingress backend).
9. **Open** `http://app.local` and sign in ([section 9](#9-authentication-and-users)).

### What you can run alone

Every `deploy-*` target is independent and idempotent. A target that needs Traefik or PostgreSQL checks for it
first and tells you which command to run. `make help` lists all targets.

### Image tags

Deployment images are pinned to `mmshalll/depi-gb:<service>-<commit hash>` in
`deploy/kubernetes/k8s/services/*/deployment.yaml` and `deploy/kubernetes/k8s/gateway/deployment.yaml`.
Jenkins updates them. To ship a change by hand, build and push an image with that tag and edit the
Deployment.

### Rollback and cleanup

- Roll back an application: revert the tag commit in Git (Argo CD reapplies) or `kubectl -n services rollout undo deployment/<name>`.
- Remove a Helm release with `helm uninstall <release> -n <namespace>` (PVCs stay; delete them yourself
  if you want the data gone).
- Delete the whole local cluster with `kind delete cluster`. That also removes all data.
- `make` never runs `kubectl delete` on namespaces or volumes.

---

## 7. Running with Docker Compose

`docker-compose.yml` (project name `inventory`) runs the stack without Kubernetes.

```bash
cp .env.example .env        # then fill in every value
docker compose up -d --build
```

Services defined: `postgres`, `keycloak`, `rabbitmq`, `product-service`, `inventory-service`,
`supplier-service`, `procurement-service`, `reporting-service`, `notification-service`, `gateway`. The
`auth-service` is under the `pending` profile and does not start by default. Ports come from `.env`
(`POSTGRES_HOST_PORT`, `KEYCLOAK_HOST_PORT`, `GATEWAY_HOST_PORT`, ...). Databases and roles are **not** created
by Compose: they are provisioned by the Ansible `postgres` role (or by `docker/postgres/init-databases.sql`
on first start of an empty volume, which only creates the database names).

> The Postgres image in Compose is `postgres:19.0-alpine3.24`; an existing data volume from an older
> major version cannot be opened by it. Use the matching major version for an old volume.

---

## 8. Database seed data

`docker/postgres/seed-data.sql` loads sample rows into the five service databases so a fresh install is not
empty (products 8, inventory 144, suppliers 15, procurement 51, notification 25 rows).

Run it **once, after the services have started** (their migrations create the tables) and only on empty tables.

```bash
# Docker Compose
docker compose exec -T postgres psql -U postgres < docker/postgres/seed-data.sql

# Kubernetes
kubectl -n infra exec -i postgresql-0 -- env PGPASSWORD='<postgres password>' psql -U postgres < docker/postgres/seed-data.sql
```

On Windows PowerShell, pipe the file instead: `Get-Content docker/postgres/seed-data.sql | <command>`.
The seed contains no login users; those live in Keycloak ([section 9](#9-authentication-and-users)).

Backups: `scripts/backup-db.sh` writes one compressed dump per database under `backups/<UTC timestamp>/`
(git-ignored) from a running PostgreSQL.

---

## 9. Authentication and users

Keycloak realm `inventory-realm` is created by the Ansible `keycloak` role (`ansible/roles/keycloak`), together
with `inventory-client`, `inventory-admin-client`, an audience mapper, the realm roles, and a system admin
user (`keycloak_system_admin_username` in the role defaults). Create your own application users as described below. The Helm chart itself only bootstraps the master-realm admin.

| Role | View products, inventory, suppliers, reports, alerts | Create, edit, delete products and suppliers |
| --- | --- | --- |
| `manager` | yes | yes |
| `staff` | yes | no |
| none | no (401/403) | no |

The policies are in `backend/shared/DepiGb.Shared/AuthExtensions.cs` (`OperateInventory` allows manager or staff;
`ManageRecords` allows manager only). Roles are read from the token's `realm_access.roles`, so they must be
**realm** roles named exactly `manager` and `staff`.

### Add a user by hand

1. Open the Keycloak admin console (`http://keycloak.local`) and sign in as the Keycloak admin (the password
   is in `keycloak-secret`).
2. Switch the realm from `master` to `inventory-realm`.
3. Realm roles: make sure `manager` and `staff` exist.
4. Users, Add user; set a username, turn on **Email verified**, save.
5. Credentials, Set password (at least 6 characters, **Temporary** off).
6. Role mapping, assign `manager` or `staff`.

The seed data is not tied to a user: any user with one of those roles sees it.

### Run the playbooks yourself

```bash
cd ansible
ansible-playbook playbooks/postgres.yml --ask-vault-pass
kubectl -n infra port-forward svc/keycloak 8080:80      # in another terminal
ansible-playbook playbooks/keycloak.yml --ask-vault-pass \
  -e keycloak_url=http://localhost:8080 \
  -e keycloak_sync_kubernetes=true -e keycloak_sync_auth_env=false
```

Without `keycloak_sync_kubernetes=true` the role updates only the local `.env` and leaves the Kubernetes
Secret stale. `ansible.cfg` is found from the current directory, so run from `ansible/`. See
[`ansible/README.md`](ansible/README.md).

The Auth Service HTTP API (register, login, refresh, logout) is documented in the archived
[`documentation/auth-service-api.md`](documentation/auth-service-api.md). That file predates the gateway, so treat its architecture
section as historical.

---

## 10. CI/CD and GitOps

### Jenkins (`ci/Jenkinsfile`)

Triggered by polling Git every five minutes (job `depi-gb-ci`, defined by Job DSL in
`deploy/kubernetes/helm/jenkins/values-k8s.yaml`). Builds run in Kubernetes agent pods (`dotnet`, `jdk` and `kaniko`
containers).

1. **Plan**: finds which services changed since the version that is deployed (a change under `backend/shared`
   rebuilds every .NET service). Skips the commit the pipeline itself made (`[skip ci]`).
2. **Test**: `dotnet test` for each changed service that has a test project (Product has none), `gradlew test` for
   Procurement.
3. **Build and push**: Kaniko builds each changed image and pushes `mmshalll/depi-gb:<service>-<short hash>` to Docker Hub.
4. **Update image tags**: edits the tag in `deploy/kubernetes/k8s/.../deployment.yaml`, commits
   `Deploy <service> at <hash> [skip ci]` and pushes to the branch.

Needs before the first run: Secret `dockerhub-credentials` and the `jenkins-github-secret` (token with **write**
access to the repository; a token for a user without write access fails with HTTP 403 at the last stage).
After changing `jenkins-github-secret`, restart `jenkins-0` (it is read at startup); `dockerhub-credentials` is read by each
build pod when it starts. Kaniko downloads the base images on every build (no cache is configured), so a build takes minutes.

### Argo CD

`deploy/argocd/application.yaml` defines Application `depi-gb` tracking branch `infra` at three paths:
`deploy/kubernetes/k8s/services`, `deploy/kubernetes/k8s/gateway` and `deploy/kubernetes/resources/ingress/services`,
with automated `prune` and `selfHeal`. It does not manage namespaces, ConfigMaps, Secrets, Helm releases or the
infrastructure Ingresses (those manifests also carry `Prune=false`). Argo CD runs with `server.insecure=true`
(HTTP only), so open it with `http://`, not `https://`.

Because `selfHeal` is on, manual `kubectl edit` changes to Argo-managed resources are reverted within minutes. Change the file in Git.

---

## 11. Monitoring and alerting

Installed by `make deploy-monitoring` (release `monitoring`, namespace `monitoring`, chart kube-prometheus-stack
94.5.0, wrapper in `deploy/kubernetes/helm/monitoring`).

| UI | URL | Login |
| --- | --- | --- |
| Grafana | `http://grafana.local` | `admin` and the generated password in Secret `monitoring-grafana` |
| Prometheus | `http://prometheus.local` | Traefik BasicAuth, user `admin`, the password you chose in `make monitoring-basic-auth` |
| Alertmanager | `http://alertmanager.local` | same BasicAuth as Prometheus |

- **Dashboard:** `depi-gb-overview.json` under `deploy/kubernetes/helm/monitoring/dashboards/`, loaded by label `grafana_dashboard`.
- **Alert rules** (`helm/monitoring/templates/alerts.yaml`): `PodCrashLooping` and `NodeNotReady`.
- **Notification:** Alertmanager sends to Telegram, reading `bot-token` and `chat-id` from Secret
  `alertmanager-telegram-secret`.
- **Scraping:** .NET services expose `/metrics`; the Traefik, Keycloak and PostgreSQL charts also ship their own ServiceMonitors/rules.
- The monitoring stack is heavy (Prometheus and Grafana take roughly 1 GB of memory together); skip it on small machines.

---

## 12. AWS with Terraform

`terraform/` contains an AWS design (VPC with two AZs, EKS with three `t3.large` nodes, EBS CSI driver, optional
ECR, optional S3 bucket, remote state bootstrap in `terraform/bootstrap`). It is **not** part of the local flow. See
[`terraform/README.md`](terraform/README.md) for the full steps.

Facts verified in the repository and in use:

- `api_public_access_cidrs` has no default; set it in `terraform.tfvars` (copy `terraform.tfvars.example`).
- Use `deploy/kubernetes/helm/traefik/values-eks.yaml` as an overlay on EKS (a `LoadBalancer` Service with an NLB); the main
  `values-k8s.yaml` is pinned for kind (`NodePort`).
- The AWS Academy Learner Lab (`voclabs` role) denies DynamoDB, S3 bucket settings and IAM role creation, and the
  `eks:CreateCluster` call was denied in the lab account used for testing. `lab_mode` (see `terraform.tfvars.lab.example`,
  `backend_local_override.tf.example`) removes the IAM/S3/DynamoDB parts, but EKS itself was still blocked there. A normal AWS
  account is required for a real cluster.
- Running it costs roughly US$0.40 per hour; destroy it when finished (steps in the Terraform README).

---

## 13. Operations and troubleshooting

| Symptom | Check |
| --- | --- |
| `kubectl` says connection refused | Docker Desktop (and the kind container) is stopped; start it, the cluster comes back with its data |
| A host name does not open | Hosts file entry missing, or Traefik is not reachable on port 80 (kind needs `deploy/kind/kind-config.yaml`; otherwise use `kubectl port-forward`) |
| Keycloak admin console shows a 3rd-party iframe timeout | `KC_HOSTNAME` / `KEYCLOAK_ISSUER` do not match the URL you use; they must be identical to the browser URL |
| Login works but pages are empty or 403 | The user has no `manager` or `staff` realm role, or the database is empty ([section 8](#8-database-seed-data)) |
| Pods `CrashLoopBackOff` after a slow start | `kubectl -n <ns> describe pod` and the logs; RabbitMQ in particular needs generous probe timeouts on a small machine |
| Jenkins pod stuck pending | `dockerhub-credentials` Secret missing in `infra` |
| Jenkins build fails at push with 403 | The GitHub token's user has no write access to the repo |
| Argo CD reverts your change | `selfHeal` is on; commit the change instead |
| ArgoCD shows a ComparisonError | A manifest in the tracked paths has invalid YAML; run `make check-manifests` |

Useful commands:

```bash
kubectl get pods -A
kubectl -n services logs deploy/product-service
kubectl -n argocd get application depi-gb
helm list -A
make verify
```

Resource use: the whole stack uses roughly 5 to 6 GB of memory (Grafana, Jenkins, Keycloak and the API
server are the largest). Uninstalling monitoring and Jenkins frees about 2 GB.

---

## 14. Known issues and inconsistencies

These were found while writing this document. They are listed so nobody trusts a stale statement.

1. **Branch mismatch.** The Jenkins job (`values-k8s.yaml`: `branches('*/backup-shal')`) and `ci/Jenkinsfile`
   (`BRANCH = 'backup-shal'`) use `backup-shal`, while the Argo CD `Application` and `deploy/kubernetes/README.md`
   say Jenkins pushes to `infra`. Pick one branch and change the Argo CD `targetRevision`, the Jenkins job and the
   Jenkinsfile together; otherwise tag commits never reach what Argo CD watches.
2. **Host names are mixed.** Ansible and most Ingresses use `*.local`; `environment/local.yaml` lists
   `jenkins.localhost` and `rabbitmq.localhost`, and `argocd.localhost` is used for Argo CD. The helm monitoring values use `.local`.
3. **Duplicate monitoring Ingresses.** `resources/ingress/grafana-ingress.yaml` and `prometheus-ingress.yaml`
   (`*.localhost`) sit next to the `monitoring/` ones (`*.local`); the Helm release renders its own Ingresses.
4. **Broken doc links.** `deploy/kubernetes/README.md` and `documentation/README.md` mention
   `deploy/kubernetes/legacy/raw-infra/`, which does not exist, and `deploy/kubernetes/README.md` links to a runbook in the root
   README that did not exist. This README replaces it.
5. **Compose.** `auth-service` is under the `pending` profile; the Postgres image major version (19) can fail on volumes
   created by an older major version.
6. **Alert coverage is small.** Only `PodCrashLooping` and `NodeNotReady` are defined.
7. **No automated tests for Product**, and no Kaniko cache, so every image build downloads the base images again.
8. **TLS is off** everywhere on the local cluster.
9. The root README used to contain Auth Service API documentation that described an earlier phase; it was moved to
   `documentation/auth-service-api.md`.

---

## 15. Repository map and further reading

```text
backend/services/<Service>/     one folder per service, each with its Dockerfile
backend/shared/DepiGb.Shared/   shared .NET code (auth policies, event contracts)
frontend/                       React + TypeScript + Vite dashboard
gateway/                        nginx.conf and the Dockerfile that builds the dashboard
docker-compose.yml, .env.example  local Docker Compose stack
docker/postgres/                init-databases.sql, seed-data.sql
deploy/kind/                    kind cluster config (ports 80/443 to Traefik)
deploy/kubernetes/helm/         Helm charts and values-k8s.yaml overrides (traefik, argocd, postgresql, rabbitmq, keycloak, jenkins, monitoring)
deploy/kubernetes/k8s/          raw manifests for the services and the gateway
deploy/kubernetes/resources/    namespaces, ConfigMaps, Ingress objects, secret templates, environments
deploy/argocd/                  Argo CD Application
ci/Jenkinsfile                  the CI pipeline
ansible/                        playbooks, roles, inventories, Vault files, vendored collections
scripts/                        backup-db.sh, check-kubernetes-secrets.sh, check-kubernetes-source.py, verify-deployment.py
terraform/                      AWS EKS design and bootstrap state stack
documentation/                  all docs: requirements, project notes, diagrams (drawio), infrastructure audit, auth API notes
Makefile                        all deployment, verification and check targets
```

Further reading:

- [`deploy/kubernetes/README.md`](deploy/kubernetes/README.md): authoritative deployment method, secret pairing, install order.
- [`deploy/kubernetes/resources/secrets/README.md`](deploy/kubernetes/resources/secrets/README.md): secret key list.
- [`deploy/kubernetes/resources/ingress/README.md`](deploy/kubernetes/resources/ingress/README.md): Ingress ownership and TLS.
- [`ansible/README.md`](ansible/README.md): Ansible layout, variables, Vault, playbooks.
- [`terraform/README.md`](terraform/README.md): AWS stack.
- [`documentation/`](documentation): requirements, diagrams, audit report and Auth API notes.
- [`documentation/infrastructure-audit-report.md`](documentation/infrastructure-audit-report.md): findings from an earlier infrastructure audit.
