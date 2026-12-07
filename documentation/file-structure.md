# Project File Structure (Minimal)

The smallest layout that still delivers everything in [`project.md`](project.md)
and [`requirements.md`](requirements.md): six independently deployable services,
one database per service, a single API gateway, RabbitMQ events, a React dashboard,
and the required DevOps pipeline.

Stack: **.NET 10 / ASP.NET Core**, **React + TypeScript + Vite**, **PostgreSQL**,
**RabbitMQ**, **Keycloak**, **nginx** (gateway), **Traefik Ingress**, **Docker**,
**Kubernetes**, **Jenkins**, **Terraform**, **Ansible**, **Prometheus + Grafana**.

> `bin/`, `obj/`, `node_modules/`, and `dist/` are build output and are not shown.

---

## 1. Non-Negotiable Rules

| Rule | How this layout keeps it |
|---|---|
| Database per service | Each service has its own `<Service>DbContext` and database. No shared tables or cross-database joins. |
| Independent deployability | Each service has its own `.csproj` and `Dockerfile`. Jenkins builds and deploys them separately. |
| Single entry point | Only the Traefik Ingress is public; the gateway and services are cluster-internal. |
| Loose coupling | Cross-service references are IDs only. Services never reference another service's project. |
| Async events | Inventory publishes stock events; Notification and Reporting consume them. |
| Contract-first | `DepiGb.Shared` contains event contracts and transport helpers only — no business logic. |
| Failure safety | Inventory uses idempotency keys and an outbox; consumers deduplicate event IDs. |
| Config over code | Secrets come from environment variables and Kubernetes Secrets, never from `appsettings.json`. |

---

## 2. Deliverables Map

| Deliverable | Location |
|---|---|
| Inventory tracking service | `backend/services/Inventory/` plus Product, Supplier, Procurement |
| Low-stock alert service | `backend/services/Notification/` |
| Web dashboard | `frontend/` |
| CI/CD pipeline | `Jenkinsfile` |
| Kubernetes deployment | `deploy/kubernetes/` (Helm for infrastructure, raw manifests for services), synced by Argo CD from `deploy/argocd/application.yaml` |
| Prometheus monitoring | `infra/monitoring/`, `deploy/kubernetes/k8s/monitoring.yaml` (planned) |
| Nginx for dashboard access | `gateway/` (nginx serves the dashboard and routes `/api`), `deploy/kubernetes/k8s/gateway/ingress.yaml` |
| Terraform for AWS EC2, S3, VPC | `infra/terraform/` |
| Ansible configuration | `infra/ansible/` |
| Git repository | Repository root |

`requirements.md` splits inventory tracking into Product, Inventory, Supplier, and
Procurement bounded contexts. Notification covers alerts and Reporting covers reports.

---

## 3. Root

```text
depi_gb/
├── README.md                    # Quick start and service map
├── .gitignore                   # Build output, secrets, local state
├── .env.example                 # Local ports and placeholder secrets
├── docker-compose.yml           # Local stack: services, Postgres, RabbitMQ, Keycloak
├── Jenkinsfile                  # Build, test, image, push, deploy pipeline
├── documentation/               # Project brief, requirements, architecture, this file
├── backend/                     # .NET services, shared contracts, tests
├── frontend/                    # React dashboard
├── gateway/                     # nginx: serves the dashboard and routes /api to the services
├── deploy/
│   ├── kubernetes/             # Helm charts + raw manifests + namespaces/configmaps/secrets/ingress
│   └── argocd/                 # Argo CD Application that syncs the raw manifest paths
├── infra/
│   ├── terraform/               # AWS VPC, EC2, S3
│   ├── ansible/                 # Server and cluster configuration
│   ├── keycloak/                # Realm and role definitions
│   ├── postgres/                # Local database bootstrap
│   └── monitoring/              # Prometheus and Grafana configuration
└── scripts/                     # Local development and deployment helpers
```

---

## 4. Backend

```text
backend/
├── DepiGb.sln
├── gateway/                     # Old YARP gateway, replaced by /gateway (nginx); not used, to be removed
├── services/
│   ├── Product/
│   ├── Inventory/
│   ├── Supplier/
│   ├── Procurement/
│   ├── Notification/
│   └── Reporting/
├── shared/
│   └── DepiGb.Shared/
└── tests/
    └── DepiGb.Tests/
```

### 4.1 Standard service files

Every service uses the same eight-file layout. No extra layers or folders.

```text
backend/services/<Service>/
├── <Service>.csproj             # Project; references DepiGb.Shared
├── Program.cs                   # DI, EF Core, JWT auth, endpoints, health, metrics
├── appsettings.json             # DB, RabbitMQ, service URLs; no secrets
├── Dockerfile                   # Multi-stage, non-root runtime image
├── Models.cs                    # Entities, enums, and API DTOs owned by this service
├── <Service>DbContext.cs        # This service's database only
├── <Service>Endpoints.cs        # Minimal API routes
└── Migrations/                  # EF Core migrations, applied at startup
```

### 4.2 Service-specific additions

| Service | Additional files | Purpose |
|---|---|---|
| **Product** | — | Standard files cover CRUD, search, and deactivation. |
| **Inventory** | `StockService.cs` | Atomic stock-in/out/adjust/transfer rules, negative-stock guard, idempotency. |
| | `OutboxPublisher.cs` | Publishes `StockChanged` / `StockBelowThreshold` after the transaction commits. |
| **Supplier** | — | Standard files cover CRUD and product links. |
| **Procurement** | `InventoryClient.cs` | Typed HTTP client for stock updates, with timeout and idempotency key. |
| **Notification** | `InventoryEventConsumer.cs` | Consumes stock events, deduplicates by event ID, creates and resolves alerts. |
| **Reporting** | `ReportingEventConsumer.cs` | Updates reporting read models from stock and receipt events. |
| | `CsvExport.cs` | Streams inventory and movement reports as CSV. |

`Models.cs` holds the extra records a service needs, for example:

- Inventory: `StockItem`, `StockMovement`, `IdempotencyRecord`, `OutboxMessage`.
- Procurement: `PurchaseOrder`, `PurchaseOrderLine`, `GoodsReceipt`, status enum.
- Notification: `Alert`, `AlertStatus`, `ProcessedEvent`.
- Reporting: inventory and movement read models, `ProcessedEvent`.

### 4.3 Gateway

```text
gateway/
├── nginx.conf                   # Route table (map $uri), rate limit, JSON errors, SPA fallback
└── Dockerfile                   # Builds frontend/ and serves it with unprivileged nginx on 8080
```

The gateway is nginx. It serves the dashboard and routes `/api/...` by path
(`/api/products`, `/api/inventory`, …) to the owning service, starts or forwards the
correlation ID, and rate-limits per client IP. It does not check tokens: every
service validates the Keycloak JWT and roles itself. Its DNS resolver, service-name
suffix and trusted proxy range come from env, so the same image runs in Docker
Compose and Kubernetes.

### 4.4 Shared project

```text
backend/shared/DepiGb.Shared/
├── DepiGb.Shared.csproj
├── Events.cs                    # EventEnvelope + all event contracts
├── RabbitMqBus.cs               # Publish/consume helpers with retry and dead-lettering
└── AuthExtensions.cs            # JWT validation setup shared by services
```

Only contracts and infrastructure helpers live here. No entities, repositories, or
business rules.

### 4.5 Tests

```text
backend/tests/DepiGb.Tests/
├── DepiGb.Tests.csproj
├── InventoryTests.cs            # Negative stock, concurrency, idempotency, transfers
├── ProcurementTests.cs          # State transitions, over-receipt, duplicate receipts
└── NotificationTests.cs         # Duplicate events, threshold recovery, alert states
```

One test project covers the rules most likely to break. Per-service test projects
can be added later if needed.

---

## 5. Frontend

```text
frontend/
├── package.json                 # React, Vite, TypeScript, TanStack Query, router
├── vite.config.ts               # Dev proxy to the gateway
├── tsconfig.json
├── index.html
└── src/                         # Built and served by gateway/Dockerfile
    ├── main.tsx                 # React bootstrap
    ├── App.tsx                  # Providers and router
    ├── api.ts                   # Fetch wrapper and all API calls
    ├── auth.tsx                 # Keycloak OIDC login, roles, protected routes
    ├── pages/
    │   ├── Dashboard.tsx        # Inventory summary and active alerts
    │   ├── Products.tsx         # Search, filter, create, edit, deactivate
    │   ├── Inventory.tsx        # Stock levels, in/out/adjust/transfer, history
    │   ├── Suppliers.tsx        # Supplier CRUD
    │   ├── Procurement.tsx      # Purchase orders, approval, receiving
    │   ├── Alerts.tsx           # Filter and acknowledge alerts
    │   └── Reports.tsx          # Reports and CSV download
    └── components/
        ├── Layout.tsx           # Sidebar, topbar, route outlet
        └── DataTable.tsx        # Shared table, pagination, empty/error states
```

---

## 6. Kubernetes

```text
deploy/
├── argocd/
│   └── application.yaml         # Argo CD syncs namespaces + configmaps + k8s + ingress
└── kubernetes/
    ├── README.md                # authoritative install order, versions, TLS prerequisites
    ├── helm/
    │   ├── traefik/             # chart 43.1.0; upstream values.yaml + values-k8s.yaml
    │   ├── argocd/              # wrapper around argo-cd 8.3.1 + values.yaml
    │   ├── postgresql/          # chart 18.12.32; one server, databases via Job
    │   ├── rabbitmq/            # chart 16.0.14
    │   ├── keycloak/            # chart 25.2.0, external PostgreSQL
    │   └── jenkins/             # chart 5.14.10
    ├── k8s/
    │   ├── infra/postgres-provision/  # idempotent database/role Job
    │   ├── services/            # namespace services: 7 Deployments + Services
    │   └── gateway/             # nginx Deployment, Service, Ingress
    ├── resources/
    │   ├── namespaces/          # services, infra, monitoring, argocd, traefik
    │   ├── configmaps/          # services-configmap, infra-configmap
    │   ├── secrets/             # *.example.yaml tracked; real payloads git-ignored
    │   └── ingress/             # Traefik Ingresses for Argo CD, Jenkins, Keycloak, RabbitMQ UI
    └── legacy/raw-infra/        # reference only; never applied
```

Planned, not built yet: `hpa.yaml` (autoscaling) and `monitoring.yaml`
(Prometheus, Grafana, node-exporter).

Notes:

- Helm is authoritative for Traefik, Argo CD, PostgreSQL, RabbitMQ, Keycloak, and
  Jenkins. Raw manifests are authoritative for the application services and the
  nginx gateway. Do not deploy both a raw and a Helm copy of the same component.
- The Bitnami PostgreSQL chart creates one server; `postgres-provision` creates
  one database and login role per service. Keycloak uses `keycloak_db` /
  `keycloak_service`.
- Secrets are `postgresql-secret`, `rabbitmq-secret`, `keycloak-secret`,
  `jenkins-admin-secret` (namespace `infra`) and `services-secrets` (namespace
  `services`). Templates are `*.example.yaml` with `CHANGE_ME`; real payloads are
  git-ignored. The per-service database passwords intentionally exist in both
  namespaces.
- Every Deployment defines resource requests/limits and readiness/liveness probes.
- Services run migrations at startup. `postgres-provision` only creates the
  databases and roles; it does not run application migrations.
- `traefik` is the only external entry point (`ingressClassName: traefik`);
  application Services stay ClusterIP. No Ingress exposes PostgreSQL or AMQP.
- TLS is not configured in Git: HTTP is redirected to HTTPS, but a certificate
  resolver or TLS Secret must be supplied before the routes work. Placeholder
  hosts (`argocd.local`, `auth.example.com`, `jenkins.example.com`,
  `rabbitmq.example.com`) must be replaced consistently in the Ingresses,
  `services-configmap`, and the Keycloak/Argo CD values.
- `monitoring.yaml` mounts ConfigMaps generated from `infra/monitoring/` and runs
  node-exporter for host/container metrics.
- `NetworkPolicy` is optional at this stage; if added, allow only gateway → services,
  services → their own database, and publishers/consumers → RabbitMQ.

---

## 7. Infrastructure

### 7.1 Terraform — AWS

```text
infra/terraform/
├── network.tf                   # VPC, public/private subnets, IGW, NAT, security groups
├── compute.tf                   # EC2: Jenkins host and Kubernetes nodes
├── storage.tf                   # S3: Terraform state and build artifacts
├── variables.tf                 # Region, CIDRs, instance types, bucket names
├── outputs.tf                   # Instance IPs, VPC/subnet IDs, bucket names
├── backend.tf                   # S3 remote state with native locking
└── terraform.tfvars.example     # Sample values; copy to terraform.tfvars locally
```

No modules or per-environment directories yet. One root configuration is enough for
the course scope; environments can be split later.

### 7.2 Ansible

```text
infra/ansible/
├── inventory.ini                # Jenkins host, control-plane, and worker nodes
├── site.yml                     # Installs Docker, k3s, and ingress-nginx
├── deploy.yml                   # Applies deploy/k8s manifests and waits for rollout
└── group_vars/all.yml           # Versions, paths, cluster token reference
```

No roles yet. Tasks live in the two playbooks and can be extracted into roles when
they grow.

### 7.3 Supporting configuration

```text
infra/
├── keycloak/
│   └── realm.json               # Realm, OIDC clients, Manager/Staff/Admin roles
├── postgres/
│   └── init.sql                 # Creates one database and role per service (local stack)
└── monitoring/
    ├── prometheus.yml           # Scrapes gateway, services, node-exporter
    └── grafana-dashboard.json   # Inventory, gateway, and alert panels
```

---

## 8. CI/CD and Scripts

`Jenkinsfile` runs one pipeline:

1. Build and test the .NET solution and the frontend.
2. Build one Docker image per changed service, tagged with the commit SHA.
3. Push images to the registry.
4. Update only the changed Deployment's image with `kubectl set image`.
5. Wait for rollout and roll back with `kubectl rollout undo` on failure.

Terraform and Ansible are run manually (or from a separate Jenkins job) because
infrastructure changes are infrequent and need approval.

```text
scripts/
├── dev-up.ps1                   # Starts docker-compose and seeds sample data
├── dev-down.ps1                 # Stops the local stack, keeps volumes
├── seed.ps1                     # Loads products, suppliers, orders, and stock
└── deploy.ps1                   # Applies Kubernetes manifests and waits for rollout
```

---

## 9. Documentation

```text
documentation/
├── project.md                   # Course brief: deliverables and tools
├── requirements.md              # Authoritative functional requirements
├── simplified-requirements.md   # Condensed requirements reference
├── arch.md                      # Runtime architecture diagram
└── file-structure.md            # This document
```

API references, ADRs, and runbooks can be added once the implementation stabilizes.

---

## 10. Ownership Map

| Data | Owner | Database | Publishes | Consumes |
|---|---|---|---|---|
| Products | Product | `product_db` | — | — |
| Stock levels and movements | Inventory | `inventory_db` | `StockChanged`, `StockBelowThreshold` | — |
| Suppliers and product links | Supplier | `supplier_db` | — | — |
| Purchase orders and receipts | Procurement | `procurement_db` | `GoodsReceived` | — |
| Alerts and delivery attempts | Notification | `notification_db` | — | `StockChanged` |
| Report read models | Reporting | `reporting_db` | — | `StockChanged`, `GoodsReceived` |
| Users and roles | Keycloak | Keycloak DB | — | — |

No cross-database foreign keys. Product and supplier IDs are opaque references.

---

## 11. Deliberate Simplifications

- **One project per service**, with no `Domain/`, `Features/`, or `Infrastructure/`
  folders. Files are added only when a service needs them.
- **One shared project** instead of separate contracts, messaging, and observability
  libraries.
- **One test project** focused on inventory, procurement, and notification rules.
- **One Terraform root configuration**, no modules or environment folders.
- **Two Ansible playbooks**, no roles.
- **One Kubernetes folder**, no Kustomize overlays or Helm charts.
- **One Jenkinsfile**, no `ci/` helper tree.
- **Startup migrations** instead of migration Jobs.
- **No API docs, ADRs, or runbooks yet**; the five project documents are enough
  until the code is running.

What is not simplified away: database-per-service, gateway-only access, idempotent
stock changes, the transactional outbox, event deduplication, health checks, metrics,
and secrets kept out of Git.
