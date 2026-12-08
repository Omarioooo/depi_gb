# Deployment

Kubernetes deployment lives entirely in `deploy/` and is driven by the root
[`Makefile`](../Makefile). This page is the short runbook; the authoritative
manifest/ownership detail is in
[`kubernetes/README.md`](kubernetes/README.md).

## Targets

| Target | Installs | Needs Traefik | Needs PostgreSQL | In `deploy-all` |
| --- | --- | --- | --- | --- |
| `make prep` | Namespaces, Secrets, ConfigMaps, preflight | no | no | yes, once |
| `make deploy-traefik` | Traefik + IngressClass | — | no | yes |
| `make deploy-db` | PostgreSQL + Ansible databases/roles | no | — | yes |
| `make deploy-rabbitmq` | RabbitMQ + management Ingress | yes | no | yes |
| `make deploy-keycloak` | Keycloak + realm/clients + Ingress | yes | yes | yes |
| `make deploy-platform` | Backend, gateway, frontend, app Ingress, monitoring | yes | no | yes |
| `make deploy-jenkins` | Jenkins + Ingress | yes | no | **no** |
| `make deploy-argocd` | Argo CD + Application; Makefile applies its Ingress | yes | no | **no** |
| `make verify` | Read-only checks for everything above except Jenkins/Argo CD | — | — | last |

`deploy-platform` fans out into `deploy-backend`, `deploy-gateway`,
`deploy-frontend`, `deploy-ingress`, and `deploy-monitoring`, in that order, so
monitoring is installed after the application Services and their `/metrics`
endpoints exist.

## Order

```text
prep
  -> deploy-traefik
  -> deploy-db
  -> deploy-rabbitmq
  -> deploy-keycloak
  -> deploy-platform
       deploy-backend
       deploy-gateway
       deploy-frontend   (dashboard is inside the gateway image)
       deploy-ingress
       deploy-monitoring
  -> verify
```

Jenkins and Argo CD are independent: they are never prerequisites of
`deploy-all` and never run as part of it.

## Ownership

| Resource | Owner |
| --- | --- |
| Traefik, PostgreSQL, RabbitMQ, Keycloak, Jenkins, Argo CD, monitoring | Helm releases in `kubernetes/helm/` |
| Databases and roles | Ansible `postgres` role (never a Kubernetes Job) |
| Keycloak realm, clients, roles | Ansible `keycloak` role |
| Namespaces, Secrets, ConfigMaps | `make prep` (raw manifests) |
| Application Deployments/Services | raw manifests in `kubernetes/k8s/{services,gateway}`; applied by `deploy-platform` and reconciled by Argo CD when installed |
| All Ingress | the owning `deploy-*` target (never Argo CD) |
| Argo CD Application | `deploy/argocd/application.yaml` (application workloads only, no Ingress) |

Argo CD reads `deploy/kubernetes/k8s/services` and `deploy/kubernetes/k8s/gateway`
from the pushed `infra` branch. It does not read any Ingress directory,
`deploy/kubernetes/helm/`, `resources/configs/`, or `resources/namespaces/`, so
it cannot apply, prune, or rewrite an Ingress or a Helm-owned resource.

Every application workload runs exactly one replica. The auth Deployment is
`replicas: 1` like the rest; there is no HPA and no duplicate Keycloak/RabbitMQ
workload.

## One-time notes

- Argo CD resolves the remote `infra` branch, not the working tree. Commit and
  push this manifests change before `make deploy-argocd`; otherwise the
  Application stays `OutOfSync` and `make deploy-argocd` fails loudly.
- Real Secret manifests are git-ignored and must exist before `make prep`.
  Templates are in `kubernetes/resources/secrets/*.example.yaml`.
- The retired raw Keycloak/RabbitMQ manifests now live in
  `kubernetes/legacy/raw-infra/` and are never applied.
- **Existing clusters only:** the previous Argo CD Application also tracked the
  Helm-owned `Service/keycloak`, `Service/rabbitmq`, and `StatefulSet/rabbitmq`.
  The narrowed Application no longer lists them, so a first sync with
  `prune: true` would delete objects that Helm owns. Before the first
  `make deploy-argocd` on a cluster built by the old layout, hand ownership back
  to Helm by removing the Argo CD tracking metadata from those three objects
  (annotation `argocd.argoproj.io/tracking-id`; do not delete the objects), or
  add `argocd.argoproj.io/sync-options: Prune=false` to them.
  Namespaces, ConfigMaps, and all Ingress manifests already carry `Prune=false`
  in Git, so the previous Application cannot prune them. Fresh clusters need no
  action.
