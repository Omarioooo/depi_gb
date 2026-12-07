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
deploy/k8s/                   Kubernetes manifests (services, gateway, infra)
deploy/argocd/                Argo CD Application that syncs deploy/k8s
deploy/helm/                  upstream Jenkins and Traefik charts (not deployed yet)
ansible/                      server configuration
documentation/                this folder
```

## Run it

**Docker Compose** (simplest):

```powershell
Copy-Item .env.example .env   # then fill in the passwords
docker compose up -d --build
```

The dashboard and API are on `GATEWAY_HOST_PORT` from `.env`.

**Kubernetes on kind** (see [diagrams/local-cluster.drawio](diagrams/local-cluster.drawio)):

1. Build each image as `depi/<name>:local` and run `kind load docker-image` for it.
   The manifests use `imagePullPolicy: Never`.
2. Create the namespaces from `deploy/k8s/namespace.yaml`.
3. Create the secrets from `.env`:
   `kubectl create secret generic depi-secrets -n depi-gb-services --from-env-file=.env`
   and the same with `infra-secrets` in `depi-gb-infra`.
4. Install ingress-nginx and Argo CD, then `kubectl apply -f deploy/argocd/application.yaml`.
   Argo CD applies everything under `deploy/k8s` from the `infra` branch.
5. kind publishes no ports, so reach the app with
   `kubectl port-forward svc/ingress-nginx-controller -n ingress-nginx 8081:80`.

## Where things stand

| Area | State |
|---|---|
| Services, dashboard, gateway | Done; every service has `/health` and `/metrics` |
| Docker Compose stack | Done |
| Kubernetes on kind, Argo CD sync | Done |
| Images | Built by hand and loaded into kind; Argo CD only syncs YAML |
| CI/CD | Not built. Plan: build and push images to a registry on every push, commit the new image tag into `deploy/k8s`, let Argo CD roll it out |
| Prometheus and Grafana | Not installed. The `/metrics` endpoints are ready to scrape |
| Terraform and AWS (EKS) | Not written. Target layout in [diagrams/cloud-cluster.drawio](diagrams/cloud-cluster.drawio) |
| Keycloak realm on a fresh cluster | Manual (restored from a database dump) |
