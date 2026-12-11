# Smart Inventory Management System

Warehouse inventory system: products, stock per location, suppliers, purchase orders,
low-stock alerts and reports, used through a web dashboard. The course brief is in
[project.md](project.md) and the rules the system must follow are in
[requirements.md](requirements.md).

## Architecture

```mermaid
flowchart LR
    User([Browser]) --> GW["nginx gateway<br/>dashboard + /api routing"]
    GW --> Auth["auth"]
    GW --> Product["product"]
    GW --> Inventory["inventory"]
    GW --> Supplier["supplier"]
    GW --> Procurement["procurement"]
    GW --> Notification["notification"]
    GW --> Reporting["reporting"]

    Auth --> KC["Keycloak"]
    Inventory -- StockChanged --> MQ[("RabbitMQ")]
    MQ --> Notification
    Procurement -- stock update --> Inventory
    Reporting -- reads --> Product
    Reporting -- reads --> Inventory

    Services["product, inventory, supplier,<br/>procurement, notification, Keycloak"] --> PG[("Postgres<br/>one database each")]
```

- The gateway is plain nginx. It serves the React dashboard, routes `/api/*` by path,
  rate-limits per client IP and returns JSON errors. It does not check tokens.
- Keycloak issues the tokens. Every service validates the token and the role itself
  (Manager, Staff, System Administrator).
- Inventory writes a stock change, its movement record and an outbox event in one
  transaction. Notification consumes the events and ignores duplicates. Reporting has no database of its own; it reads from Product and Inventory over HTTP.

## Services

| Service | Owns | Database | Stack |
|---|---|---|---|
| auth | nothing; wraps Keycloak sign-in and user admin | none (Keycloak's own `keycloak_db`) | .NET 10 |
| product | products | `product_db` | .NET 10 |
| inventory | stock, locations, movements, outbox | `inventory_db` | .NET 10 |
| supplier | suppliers, supplier-product links | `supplier_db` | .NET 10 |
| procurement | purchase orders, receipts | `procurement_db` | Spring Boot |
| notification | low-stock alerts | `notification_db` | .NET 10 |
| reporting | nothing; builds reports and CSV exports on request | none | .NET 10 |

Every .NET service exposes `/health` and `/metrics` (Prometheus). Procurement
exposes the same two paths through Spring Boot Actuator.

## Repository layout

```text
backend/services/<Service>/   one folder per service, each with its own Dockerfile
backend/shared/               event contracts and helpers shared by the .NET services
frontend/                     React + TypeScript + Vite dashboard
gateway/                      nginx config and the Dockerfile that builds the dashboard
docker-compose.yml            full local stack
deploy/kubernetes/helm/       Helm charts for Traefik, Argo CD, PostgreSQL, RabbitMQ, Keycloak, Jenkins, monitoring
deploy/kubernetes/k8s/        raw manifests for the services and the gateway
deploy/kubernetes/resources/  namespaces, ConfigMaps, Ingress objects, secret templates
deploy/kubernetes/legacy/     retired raw manifests; reference only, never applied
deploy/argocd/                Argo CD Application for the application manifests
ansible/                      server configuration, including the Keycloak realm
documentation/                this folder (requirements, diagrams, audit report, Auth API notes, infographic)
```

## Run it

**Docker Compose** (simplest):

```powershell
Copy-Item .env.example .env   # then fill in the passwords
docker compose up -d --build
```

The dashboard and API are on `GATEWAY_HOST_PORT` from `.env`.

**CI/CD flow** (Jenkins builds and pushes images, Argo CD deploys):

![CI/CD pipeline](diagrams/cicd-pipeline.png)

**Kubernetes** (see [diagrams/local-cluster.drawio](diagrams/local-cluster.drawio)):

1. Images come from Docker Hub (`mmshalll/depi-gb`, one tag per service such as
   `inventory-service-c1332a6`), so nothing needs building or loading into the
   cluster. To ship a change: build the image, tag it
   `mmshalll/depi-gb:<service>-<commit hash>` (`git rev-parse --short HEAD`),
   `docker push` it, and change the tag in that service's Deployment under
   `deploy/kubernetes/k8s/`.
2. Run `make deploy-all`. It prepares namespaces/Secrets/both ConfigMaps, then
   installs Traefik, PostgreSQL (with Ansible database/role provisioning),
   RabbitMQ, Keycloak (with the Ansible realm/clients), and the platform
   (backend, gateway, frontend, application Ingress). It is idempotent and
   applies the application manifests directly; it does not install Jenkins,
   Argo CD, or monitoring. Use `make deploy-jenkins`, `make deploy-argocd`, and
   `make deploy-monitoring` separately. Monitoring also needs the git-ignored
   BasicAuth file created once with `make monitoring-basic-auth`; override its
   path with `MONITORING_BASIC_AUTH_FILE`. See
   [deploy/kubernetes/README.md](../deploy/kubernetes/README.md).
3. Argo CD is optional. Once installed with `make deploy-argocd`, it converges
   the application Deployments, Services, and application Ingress from the
   pushed `infra` branch. Makefile/Helm/Ansible keep namespaces, Secrets, both
   ConfigMaps, infrastructure Ingress, every Helm release, and the
   Ansible-provisioned resources.
4. Reach Traefik through its LoadBalancer or `kubectl port-forward`. The
   committed hosts are `*.local` and the routes are plain HTTP; add a TLS
   Secret and `tls` blocks before exposing them externally.

## Where things stand

| Area | State |
|---|---|
| Services, dashboard, gateway | Done; every service has `/health` and `/metrics` |
| Docker Compose stack | Done |
| Kubernetes manifests and Helm charts | Written; `make deploy-all` applies the application manifests after the Helm infrastructure; Argo CD can converge them from `infra` when installed |
| Images | Built and pushed by hand to Docker Hub (`mmshalll/depi-gb`); the manifests pull them. A new version needs a new tag in git for Argo CD to roll it out |
| CI/CD | Jenkins is installed separately by `make deploy-jenkins`; the pipeline is in `ci/Jenkinsfile` |
| Prometheus and Grafana | Helm deployment, application and cluster dashboards, and alert rules are available. See the [monitoring runbook](../deploy/kubernetes/helm/monitoring/README.md) for installation and verification. |
| Terraform and AWS (EKS) | Not written. Target layout in [diagrams/cloud-cluster.drawio](diagrams/cloud-cluster.drawio) |
| Keycloak realm on a fresh cluster | Created by the Ansible `keycloak` role after Keycloak starts |
