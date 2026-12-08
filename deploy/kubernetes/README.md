# Kubernetes deployment

This directory is the only Kubernetes deployment definition. The raw manifests
under `deploy/k8s/` and `deploy/helm/` are deleted; `legacy/raw-infra/` is
reference material and is never applied.

## Authoritative deployment method

| Component | Method | Namespace | Release / objects |
| --- | --- | --- | --- |
| Traefik | Helm (`helm/traefik`) | `traefik` | release `traefik` |
| Argo CD | Helm (`helm/argocd`, wrapper around argo-cd 8.3.1) | `argocd` | release `argocd` |
| PostgreSQL | Helm (`helm/postgresql`, chart 18.12.32) | `infra` | release `postgresql` |
| PostgreSQL databases/roles | Ansible (`ansible/playbooks/postgres.yml`, temporary `kubectl port-forward`) | `infra` | `postgres-provision-with-port-forward` |
| RabbitMQ | Helm (`helm/rabbitmq`, CloudPirates chart 0.21.34) | `infra` | release `rabbitmq` |
| Keycloak | Helm (`helm/keycloak`, chart 25.2.0) | `infra` | release `keycloak` |
| Jenkins | Helm (`helm/jenkins`, chart 5.14.10) | `infra` | release `jenkins` |
| Prometheus, Grafana, Alertmanager | Helm (`helm/monitoring`, kube-prometheus-stack 94.5.0) | `monitoring` | release `depi-monitoring` |
| Application services + gateway | Raw manifests (`k8s/`), synced by Argo CD | `services` | Deployments/Services |
| ConfigMaps and namespaces | Raw manifests (`resources/`) | `services`, `infra` | see files |
| Ingress | Raw manifests (`resources/ingress/`) | per backend | Traefik `Ingress` objects |

The `values.yaml` files are the unmodified upstream chart defaults. Project
overrides live in `values-k8s.yaml` next to each chart. Do not copy upstream
defaults into the override file.

## Prerequisites

- Kubernetes 1.30+ (the Traefik chart requires it), `kubectl`, Helm 3/4.
- A default StorageClass named `standard`, or change `storageClass` in the
  PostgreSQL/RabbitMQ/Jenkins override files.
- A LoadBalancer implementation for the Traefik Service, or change
  `service.spec.type` in `helm/traefik/values-k8s.yaml`.
- TLS: no certificate resolver or TLS Secret is committed. Choose cert-manager
  or a pre-created `kubernetes.io/tls` Secret, then add the `tls` blocks to the
  Ingress objects and replace the placeholder hosts. Until then Traefik
  redirects HTTP to HTTPS and the routes are not reachable. See
  `resources/ingress/README.md`.
- Replace every placeholder host consistently: `argocd.local`,
  `auth.example.com`, `jenkins.example.com`, `rabbitmq.example.com`.

## Secrets

Create the Secrets before installing the charts. Templates are in
`resources/secrets/*.example.yaml`; real files are git-ignored. The local
payloads were populated from `.env` and the sibling `services-secrets` copy and
are mode `0600`. The Jenkins admin password remains externally managed; see
`resources/secrets/README.md` for the key list. Do not generate replacements
unless that is an explicit decision. The Ansible Vault values could not be read
without the Vault password, so Vault-to-Secret equality is still a manual check.

| Secret | Namespace | Keys |
| --- | --- | --- |
| `postgresql-secret` | `infra` | `postgres-password`, `<service>-db-password` |
| `rabbitmq-secret` | `infra` | `password`, `erlang-cookie` |
| `keycloak-secret` | `infra` | `admin-password`, `database-password` |
| `jenkins-admin-secret` | `infra` | `jenkins-admin-user`, `jenkins-admin-password` |
| `services-secrets` | `services` | per-service DB passwords, `RABBITMQ_USER`, `RABBITMQ_PASSWORD`, Keycloak client secrets |

The same database password must appear in `postgresql-secret` and
`services-secrets`; Secrets cannot be read across namespaces. For production,
use External Secrets Operator or another external secret store instead of
copying payloads by hand. Never commit a real Secret and never print its
contents.

### Credential pairing with Ansible Vault

The Ansible `postgres` role and Kubernetes copies must not disagree. Ansible
re-applies role passwords and database owners. Keep these pairs identical:

| Kubernetes Secret key | Ansible Vault variable |
| --- | --- |
| `postgresql-secret.postgres-password` | `vault_postgres_admin_password` |
| `postgresql-secret.product-db-password` | `vault_product_db_password` |
| `postgresql-secret.inventory-db-password` | `vault_inventory_db_password` |
| `postgresql-secret.procurement-db-password` | `vault_procurement_db_password` |
| `postgresql-secret.notification-db-password` | `vault_notification_db_password` |
| `postgresql-secret.supplier-db-password` | `vault_supplier_db_password` |
| `postgresql-secret.keycloak-db-password` | `vault_keycloak_db_password` |
| `keycloak-secret.database-password` | `vault_keycloak_db_password` |
| `keycloak-secret.admin-password` | `vault_keycloak_admin_password` |
| `services-secrets.<SERVICE>_DB_PASSWORD` | the matching `postgresql-secret` key |
| `services-secrets.RABBITMQ_PASSWORD` | `rabbitmq-secret.password` |
| `services-secrets.RABBITMQ_USER` | RabbitMQ `auth.username` (`admin`) |

`services-secrets.KEYCLOAK_CLIENT_SECRET` and
`KEYCLOAK_ADMIN_CLIENT_SECRET` are generated by Keycloak when the Ansible
`keycloak` role creates the clients; copy them into the Secret, never into Git.

## Keycloak realm provisioning

The Keycloak Helm chart bootstraps only the master-realm administrator. The
`inventory-realm`, `inventory-client`, `inventory-admin-client`, roles and
audience mapper are created by the Ansible `keycloak` role. After Keycloak is
running, port-forward it and run the role with an overridden URL:

```bash
kubectl -n infra port-forward svc/keycloak 8080:80
cd ansible
ansible-playbook playbooks/keycloak.yml --ask-vault-pass \
  -e keycloak_url=http://localhost:8080
```

The role writes generated client secrets to the untracked `.env`; copy those
values into `services-secrets`. Do not run this against production without
reviewing the playbook, and never print the Vault or generated values.

## Install order

```bash
# 1. Namespaces
kubectl apply -f deploy/kubernetes/resources/namespaces

# 2. Secrets (after copying the examples and replacing CHANGE_ME)
kubectl apply -f deploy/kubernetes/resources/secrets/postgresql-secret.yaml
kubectl apply -f deploy/kubernetes/resources/secrets/rabbitmq-secret.yaml
kubectl apply -f deploy/kubernetes/resources/secrets/keycloak-secret.yaml
kubectl apply -f deploy/kubernetes/resources/secrets/jenkins-admin-secret.yaml
kubectl apply -f deploy/kubernetes/resources/secrets/services-secrets.yaml

# 3. Infrastructure Helm releases that do not need application databases
helm upgrade --install traefik deploy/kubernetes/helm/traefik \
  -n traefik -f deploy/kubernetes/helm/traefik/values-k8s.yaml
helm upgrade --install argocd deploy/kubernetes/helm/argocd \
  -n argocd -f deploy/kubernetes/helm/argocd/values.yaml
helm upgrade --install postgresql deploy/kubernetes/helm/postgresql \
  -n infra -f deploy/kubernetes/helm/postgresql/values-k8s.yaml

# 4. Non-secret Kubernetes configuration; matching Ansible values stay in inventory/Vault.
kubectl apply -f deploy/kubernetes/resources/configs/infra-configmap.yaml

# 5. Create the logical databases and roles before Keycloak starts.
make postgres-wait
make postgres-provision-with-port-forward

# 6. Remaining infrastructure Helm releases
helm upgrade --install rabbitmq deploy/kubernetes/helm/rabbitmq \
  -n infra -f deploy/kubernetes/helm/rabbitmq/values-k8s.yaml
helm upgrade --install keycloak deploy/kubernetes/helm/keycloak \
  -n infra -f deploy/kubernetes/helm/keycloak/values-k8s.yaml
helm upgrade --install jenkins deploy/kubernetes/helm/jenkins \
  -n infra -f deploy/kubernetes/helm/jenkins/values-k8s.yaml

# 7. Argo CD Application. Its sync creates remaining ConfigMaps, application
#    workloads and Ingresses; PostgreSQL provisioning has already completed.
kubectl apply -f deploy/argocd/application.yaml

# 8. Monitoring. Argo CD supplies the application Services it discovers.
helm dependency build deploy/kubernetes/helm/monitoring
helm upgrade --install depi-monitoring deploy/kubernetes/helm/monitoring \
  -n monitoring -f deploy/kubernetes/helm/monitoring/values-k8s.yaml \
  --wait --timeout 10m
```

See the [monitoring runbook](helm/monitoring/README.md) for dashboards, credentials,
scrape verification, and the alert demo.

PostgreSQL provisioning with `postgres-provision-with-port-forward` runs the
existing Ansible `postgres` role and is idempotent. It reapplies matching role
passwords and database owners; it does not recreate PostgreSQL, drop databases,
or delete PVCs/data. Re-run `make postgres-provision-with-port-forward`. If a
credential changes, first update every required matching source (Ansible Vault,
`postgresql-secret`, `services-secrets`, Keycloak, and applications as
applicable); do not reset a database or Kubernetes Job.

## Validation without a cluster

```bash
helm lint deploy/kubernetes/helm/postgresql -f deploy/kubernetes/helm/postgresql/values-k8s.yaml
helm template postgresql deploy/kubernetes/helm/postgresql -n infra \
  -f deploy/kubernetes/helm/postgresql/values-k8s.yaml
# repeat for rabbitmq, keycloak, jenkins, traefik, argocd
```

## Notes

- Keycloak's public issuer is `https://auth.example.com/realms/inventory-realm`.
  `KEYCLOAK_BASE_URL` stays cluster-internal (`http://keycloak.infra.svc.cluster.local`);
  `KC_HOSTNAME_BACKCHANNEL_DYNAMIC=true` keeps internal OIDC discovery usable.
- Argo CD runs with `server.insecure=true` because Traefik terminates TLS.
- Traefik's dashboard is disabled (`api.dashboard=false`, dashboard IngressRoute
  disabled).
- PostgreSQL and RabbitMQ have no Ingress except the RabbitMQ management UI;
  AMQP 5672 and PostgreSQL 5432 are never exposed.
