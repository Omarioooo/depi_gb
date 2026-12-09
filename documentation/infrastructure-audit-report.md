# Infrastructure audit report

> **Historical document.** This report describes the repository as it was on
> 2026-12-07 and contains paths and commands that have since changed. For the
> current deployment model use [`deploy/README.md`](../deploy/README.md) and
> [`deploy/kubernetes/README.md`](../deploy/kubernetes/README.md). In particular,
> Ingress manifests now live in per-owner directories under
> `deploy/kubernetes/resources/ingress/`, and the retired raw infrastructure
> manifests are under `deploy/kubernetes/legacy/raw-infra/`.

**Date:** 2026-12-07  
**Branch:** `infra`  
**Scope:** Kubernetes manifests, Helm values, Argo CD, Ansible provisioning, secrets, ingress, and environment configuration.  
**Method:** Static review and read-only validation. No `kubectl apply`, Helm install/upgrade/uninstall, Ansible playbook, migration, or live-cluster mutation was run.

**Tool versions used for validation**

| Tool | Version |
| --- | --- |
| Helm | 4.3.2 |
| Traefik chart | 43.1.0 (Traefik v3.8.0) |
| Argo CD chart | argo-cd 8.3.1 (wrapped by local chart 0.3.0) |
| PostgreSQL chart | 18.12.32 (PostgreSQL 18.7.0) |
| RabbitMQ chart | CloudPirates 0.21.34 (RabbitMQ 4.4.0, image `4.4.0-management`) |
| Keycloak chart | 25.2.0 (Keycloak 26.3.3) |
| Jenkins chart | 5.14.10 (Jenkins 2.580.3) |

**Status legend**

- **Completed** — fixed in the repository and statically validated.
- **Partially completed** — the repository side is fixed, but a manual or external prerequisite remains.
- **Not completed** — identified but deliberately left unchanged.
- **Manual action** — cannot be completed without a credential, certificate, domain, or live cluster.

## Summary

| ID | Finding | Severity | Status |
| --- | --- | --- | --- |
| INF-01 | Helm charts had project overrides replacing upstream `values.yaml`, causing nil-pointer lint/render failures | High | Completed |
| INF-02 | Argo CD wrapper values were not nested under the `argocd` dependency alias | High | Completed |
| INF-03 | Keycloak used unsupported proxy keys, wrong external database/user, and no public hostname | High | Completed |
| INF-04 | PostgreSQL chart created only one database/user; per-service databases and roles were missing | Critical | Completed |
| INF-05 | RabbitMQ secret key was not configured; username did not match the application contract | High | Completed |
| INF-06 | Jenkins referenced an admin Secret that had no template | Medium | Completed |
| INF-07 | Application ConfigMap/Secret names and connection strings did not match the application code or Helm releases | High | Completed |
| INF-08 | Raw and Helm definitions both owned PostgreSQL, RabbitMQ, and Keycloak | High | Completed |
| INF-09 | Argo CD Application pointed at non-existent paths and the `default` namespace | High | Completed |
| INF-10 | Ingress backends, ports, and placeholder hosts were unverified and TLS was undefined | Medium | Partially completed |
| INF-11 | Secrets were shared by legacy names and real payloads were not git-ignored | High | Partially completed |
| INF-12 | Ansible PostgreSQL provisioning covered only three databases | High | Completed |
| INF-13 | The `manager` realm role was missing from Ansible | Medium | Completed |
| INF-14 | `.env.example` did not document the issuer variable used by the applications | Low | Completed |
| INF-15 | The file-structure document described paths and components that no longer exist | Medium | Partially completed |
| INF-16 | `ansible-lint` failed before linting because `.ansible-lint` parsed as `null` | Low | Completed |
| INF-17 | Docker Compose still uses the PostgreSQL superuser instead of the per-service roles | Medium | Not completed |
| INF-18 | Traefik was reviewed but intentionally kept as the existing installation | Info | Completed |
| INF-19 | Obsolete `auth_db` was still provisioned in Ansible, the Kubernetes Job, Secrets, and the auth Deployment | Critical | Completed |
| INF-20 | Procurement/notification/supplier passwords differed between `postgresql-secret` and `services-secrets` | High | Completed |
| INF-21 | The PostgreSQL provisioning script hardcoded role and database names | Medium | Completed |
| INF-22 | Keycloak credentials were consistent where readable; Ansible Vault still needs manual verification | Medium | Partially completed |
| INF-23 | Dead Auth DB code and stale Auth database documentation remained after a merge | Medium | Completed |
| INF-24 | RabbitMQ username differs between the Helm release and `services-secrets`/`.env` | High | Partially completed |

The main remaining blockers are external: TLS certificates and real hostnames, Ansible Vault alignment with the Kubernetes Secrets, RabbitMQ PVC/data and broker-user migration from the old Bitnami release, Keycloak realm/client provisioning against the in-cluster instance, and a cluster that provides the `standard` StorageClass, a LoadBalancer implementation, and the locally built images.

---

## INF-01 — Helm values replaced chart defaults

**Original finding (confirmed):**  
`deploy/kubernetes/helm/{keycloak,postgresql,rabbitmq,jenkins,traefik}/values.yaml` contained only project overrides. Helm merges values but does not merge a partial `values.yaml` with the packaged defaults. The trimmed files caused nil-pointer failures such as Keycloak `tls.enabled`, PostgreSQL `passwordUpdateJob.enabled`, RabbitMQ `ldap.enabled`, Jenkins `serviceAccountAgent.create`, and Traefik `serviceAccount.name`.

**Files changed:**

- Restored the exact upstream defaults:
  - `deploy/kubernetes/helm/keycloak/values.yaml`
  - `deploy/kubernetes/helm/postgresql/values.yaml`
  - `deploy/kubernetes/helm/rabbitmq/values.yaml`
  - `deploy/kubernetes/helm/jenkins/values.yaml`
  - `deploy/kubernetes/helm/traefik/values.yaml`
- Added project override files:
  - `deploy/kubernetes/helm/keycloak/values-k8s.yaml`
  - `deploy/kubernetes/helm/postgresql/values-k8s.yaml`
  - `deploy/kubernetes/helm/rabbitmq/values-k8s.yaml`
  - `deploy/kubernetes/helm/jenkins/values-k8s.yaml`
  - `deploy/kubernetes/helm/traefik/values-k8s.yaml`
- Added install instructions in `deploy/kubernetes/README.md`.

**Fix:** Each chart now keeps upstream defaults in `values.yaml`; deployment-specific changes live in `values-k8s.yaml`. Install with `-f values-k8s.yaml` as documented.

**Validation:**

- `cmp` confirmed all five restored `values.yaml` files are byte-identical to the fetched upstream files for the pinned chart versions.
- `helm lint` passed for all six charts.
- `helm template` succeeded for all six charts.

**Remaining issue:** None for rendering. Runtime behavior still depends on the prerequisites in INF-10, INF-11, and the deployment section.

**Deployment prerequisite:** Use the documented `-f values-k8s.yaml` flag; do not install with only `values.yaml` if project overrides are required.

---

## INF-02 — Argo CD wrapper values were nested incorrectly

**Original finding (confirmed):**  
`deploy/kubernetes/helm/argocd/Chart.yaml` declares the dependency with `alias: argocd`, but the wrapper `values.yaml` had argo-cd keys at the root. The dependency therefore used its own defaults: `server.insecure` stayed `false`, notifications stayed enabled, and the configured domain was ignored.

**Files changed:**

- `deploy/kubernetes/helm/argocd/values.yaml`

**Fix:** Moved all argo-cd settings under `argocd:`. Kept `httpRoute` at the wrapper root because it is a wrapper template switch, not an argo-cd value. Explicitly disabled notifications, kept the server ClusterIP, disabled the chart Ingress, and set `server.insecure: "true"` for TLS termination at Traefik.

**Validation:**

- `helm lint deploy/kubernetes/helm/argocd` passed.
- `helm template argocd ... -n argocd -f values.yaml` produced the expected resources.
- Rendered `argocd-cm` contains `url: https://argocd.local`.
- Rendered `argocd-cmd-params-cm` contains `server.insecure: "true"`.
- No `argocd-notifications` resources were rendered.
- The rendered server Service is `ClusterIP` on port `80`.

**Remaining issue:** `argocd.local` is a placeholder. The Argo CD Ingress and `global.domain` must use the same real hostname.

**Deployment prerequisite:** Provide the real Argo CD hostname and a TLS certificate.

---

## INF-03 — Keycloak proxy, external database, and hostname

**Original finding (confirmed):**  
`deploy/kubernetes/helm/keycloak/values.yaml` used `proxy.headers`, which is not a chart 25.2.0 value. External database settings used `bitnami_keycloak` / `bn_keycloak` while the intended database was `keycloak_db` / `keycloak_service`. `KC_HOSTNAME` was unset, so the issuer could not match `Keycloak__Issuer`. The chart Ingress and standalone Ingress would also have created two owners for the same route.

**Files changed:**

- `deploy/kubernetes/helm/keycloak/values-k8s.yaml`
- `deploy/kubernetes/resources/configs/services-configmap.yaml`
- `deploy/kubernetes/resources/ingress/keycloak-ingress.yaml`
- `deploy/kubernetes/resources/ingress/README.md`

**Fix:**

- Replaced the invalid proxy key with `proxyHeaders: xforwarded` and kept `httpEnabled: true`.
- Set `fullnameOverride: keycloak` and `service.type: ClusterIP`.
- Disabled the chart Ingress; the standalone Ingress owns the route.
- Configured `externalDatabase.host: postgresql.infra.svc.cluster.local`, `user: keycloak_service`, `database: keycloak_db`, and `existingSecret: keycloak-secret` with `existingSecretPasswordKey: database-password`.
- Configured `auth.existingSecret: keycloak-secret` with `passwordSecretKey: admin-password`.
- Set `KC_HOSTNAME=https://auth.example.com` and added `KC_HOSTNAME_BACKCHANNEL_DYNAMIC=true` so internal OIDC discovery can return cluster-local backchannel endpoints while tokens keep the public issuer.
- Set `KEYCLOAK_ISSUER=https://auth.example.com/realms/inventory-realm`; `KEYCLOAK_BASE_URL` remains `http://keycloak.infra.svc.cluster.local`.

**Validation:**

- Keycloak lint and template passed.
- Render contains `KC_PROXY_HEADERS: xforwarded`, `KC_DB_URL: jdbc:postgresql://postgresql.infra.svc.cluster.local:5432/keycloak_db`, `KC_DB_USERNAME: keycloak_service`, `KC_HOSTNAME: https://auth.example.com`, and `KC_HOSTNAME_BACKCHANNEL_DYNAMIC: "true"`.
- Render has no chart Ingress; the Service is ClusterIP with port `80` and target port `8080`.
- The standalone Ingress backend `infra/keycloak:80` resolves to the rendered Service.

**Remaining issue:** The placeholder hostname and TLS certificate are not real. The Keycloak realm and clients are not created by the Helm chart.

**Deployment prerequisite:** Replace `auth.example.com` consistently in the Keycloak values, `services-configmap`, and Ingress; provide TLS; run the Ansible Keycloak role against the in-cluster Keycloak (see `deploy/kubernetes/README.md`).

---

## INF-04 — Per-service PostgreSQL provisioning was missing

**Original finding (confirmed):**  
The PostgreSQL chart creates one server and at most one application database/user. The intended databases were `auth_db`, `product_db`, `inventory_db`, `procurement_db`, `notification_db`, `supplier_db`, and `keycloak_db`, each owned by a matching service role. The raw PostgreSQL StatefulSet also referenced a `postgres-init` ConfigMap that did not exist.

**Files changed:**

- `deploy/kubernetes/helm/postgresql/values-k8s.yaml`
- `deploy/kubernetes/k8s/infra/postgres-provision/configmap.yaml`
- `deploy/kubernetes/k8s/infra/postgres-provision/job.yaml`
- `deploy/kubernetes/resources/configs/infra-configmap.yaml`
- `deploy/kubernetes/resources/secrets/postgresql-secret.example.yaml`
- `ansible/roles/postgres/defaults/main.yml`

**Fix:**

- PostgreSQL chart now runs with the `postgres` admin user and the `postgres-password` key only; no chart-managed application user is created.
- Added an idempotent `postgres-provision` Job. It creates missing roles/databases, re-applies role passwords, and changes database owners. It creates one database and login role per service plus `keycloak_db`/`keycloak_service`.
- Added the per-service password contract to `postgresql-secret.example.yaml`.
- Ansible now defines the same seven databases and owners.

> **Revision 2:** `auth_db` was removed, leaving the six expected services (INF-19).

**Validation:**

- PostgreSQL lint and template passed; render mounts `postgresql-secret` and reads `postgres-password`.
- The `provision.sh` block passes `sh -n`.
- ConfigMap and Secret references in the Job resolve to `infra-configmap` and the documented `postgresql-secret` keys.
- The Job uses `postgres:18-alpine` against the chart's PostgreSQL 18.7.0 server.

**Remaining issue:** No Kubernetes Job immutability remains. Ansible provisioning is idempotent, but credential equality across encrypted Ansible Vault, `postgresql-secret`, `services-secrets`, Keycloak, and consumers must be verified **in memory without printing**; no database, permission, PVC, or data reset is proposed. Live PostgreSQL permissions/data were not inspected in this repo-only change.

**Deployment prerequisite:** Create `postgresql-secret` + matching Ansible Vault + `services-secrets` passwords; install PostgreSQL; run `make postgres-config`; run `make postgres-provision-with-port-forward`; then start Keycloak.

> **Revision 4:** Kubernetes `k8s/infra/postgres-provision/` was removed. Ansible
> `postgres.yml`, invoked through `postgres-provision-with-port-forward`, is now
> the sole PostgreSQL provisioning mechanism. The existing six service databases
> + roles and `keycloak_db`/`keycloak_service` are unchanged. Historical
> Revision 1/2 findings above describe the superseded Kubernetes Job, not current
> repo contents. No PostgreSQL PVC, database, permission, or credential reset is
> part of this migration.

---

## INF-05 — RabbitMQ secret key and username

**Original finding (confirmed):**  
The RabbitMQ chart was configured with `auth.existingPasswordSecret` but not `auth.existingSecretPasswordKey`, so it expected the default `rabbitmq-password` key while the project Secret contract was undocumented. The chart username and `.env` username were not aligned.

**Files changed:**

- `deploy/kubernetes/helm/rabbitmq/values-k8s.yaml`
- `deploy/kubernetes/resources/secrets/rabbitmq-secret.example.yaml`
- `deploy/kubernetes/resources/secrets/services-secrets.example.yaml`

**Fix (original, Bitnami chart):** Set `auth.username: depi`, `auth.existingPasswordSecret: rabbitmq-secret`, and the explicit `auth.existingSecretPasswordKey: rabbitmq-password`. The example Secrets use the same username and key.

**Validation (original, Bitnami chart):**

- RabbitMQ lint and template passed.
- Render reads `rabbitmq-secret` and uses `RABBITMQ_PASSWORD_FILE=/opt/bitnami/rabbitmq/secrets/rabbitmq-password`.
- The rendered Service exposes only `5672` (AMQP) and `15672` (management), type ClusterIP.

> **Revision 3 (current):** The Bitnami RabbitMQ chart was replaced by the
> CloudPirates chart `0.21.34` (app `4.4.0`, image tag `4.4.0-management`). The
> Secret contract is now `rabbitmq-secret.password` and
> `rabbitmq-secret.erlang-cookie`, the chart username is `admin`, and the
> validation script, examples, and documentation were aligned. The original
> Bitnami setting names above (`auth.existingPasswordSecret`,
> `auth.existingSecretPasswordKey`, `rabbitmq-password`, `depi`,
> `RABBITMQ_PASSWORD_FILE`, `/opt/bitnami/...`) are historical and must not be
> reintroduced.

**Current configuration (`deploy/kubernetes/helm/rabbitmq/values-k8s.yaml`):**

- `auth.username: admin`
- `auth.existingSecret: rabbitmq-secret`
- `auth.existingPasswordKey: password`
- `auth.existingErlangCookieKey: erlang-cookie`
- `image.tag: "4.4.0-management"`
- `fullnameOverride: rabbitmq`, Service type ClusterIP, ports `5672` and `15672`

**Current validation:** `make check-helm` lints and renders the chart; the render
produces a Service named `rabbitmq` (`5672`→`amqp`, `15672`→`mgmt`),
`RABBITMQ_DEFAULT_USER=admin`, `RABBITMQ_DEFAULT_PASS` from
`rabbitmq-secret.password`, and `RABBITMQ_ERLANG_COOKIE` from
`rabbitmq-secret.erlang-cookie`. The PVC template is still `data` (`1Gi`,
`standard`, `ReadWriteOnce`), so the claim name `data-rabbitmq-0` is unchanged.
`scripts/check-kubernetes-secrets.sh` now validates `password`,
`erlang-cookie`, `RABBITMQ_USER=admin`, and the
`rabbitmq-secret.password` ↔ `services-secrets.RABBITMQ_PASSWORD` match.

**Remaining issue:** No automatic rotation; changing the password requires
updating both `rabbitmq-secret` and `services-secrets` and restarting consumers.
The bigger risk is data migration: Bitnami mounted the PVC at
`/opt/bitnami/rabbitmq/.rabbitmq/mnesia` while CloudPirates mounts
`/var/lib/rabbitmq`, and an existing broker may still have only the `depi` user.
Repository rendering does not prove PVC contents, cookie alignment, or a
broker-side `admin` user.

**Deployment prerequisite:** `infra/rabbitmq-secret` must contain `password` and
`erlang-cookie`, `services-secrets.RABBITMQ_PASSWORD` must equal the former,
`services-secrets.RABBITMQ_USER=admin`, and the existing PVC/broker state must be
verified (and backed up) before any `helm upgrade`. `make secrets-apply` only
creates missing Secrets; it does not repair old keys on an existing Secret.

---

## INF-06 — Jenkins admin Secret template

**Original finding (confirmed):**  
The Jenkins values referenced `jenkins-admin-secret`, but no template existed for it and `controller.admin.createSecret` behavior was ambiguous.

**Files changed:**

- `deploy/kubernetes/helm/jenkins/values-k8s.yaml`
- `deploy/kubernetes/resources/secrets/jenkins-admin-secret.example.yaml`

**Fix:** Set `controller.admin.createSecret: false`, `existingSecret: jenkins-admin-secret`, and the explicit keys `jenkins-admin-user` / `jenkins-admin-password`. Added the missing template.

**Validation:**

- Jenkins lint and template passed.
- Render reads `jenkins-admin-secret` with both keys.
- The controller Service is ClusterIP on `8080`; the standalone Ingress uses that port.
- Dynamic agents remain enabled (the chart default), so Jenkins can run builds.

**Remaining issue:** The admin password is manually managed.

**Deployment prerequisite:** Create `jenkins-admin-secret` in `infra` with a strong password.

---

## INF-07 — ConfigMap, Secret, and connection-string alignment

**Original finding (confirmed):**  
Application Deployments referenced legacy ConfigMap/Secret names and the `postgres` superuser. The Auth Service had no `ConnectionStrings__AuthDb` at all. `services-configmap` used non-canonical Keycloak values and an internal issuer. `infra-configmap` still described raw PostgreSQL settings.

**Files changed:**

- `deploy/kubernetes/resources/configs/services-configmap.yaml`
- `deploy/kubernetes/resources/configs/infra-configmap.yaml`
- `deploy/kubernetes/k8s/services/auth/deployment.yaml`
- `deploy/kubernetes/k8s/services/product/deployment.yaml`
- `deploy/kubernetes/k8s/services/inventory/deployment.yaml`
- `deploy/kubernetes/k8s/services/procurement/deployment.yaml`
- `deploy/kubernetes/k8s/services/notification/deployment.yaml`
- `deploy/kubernetes/k8s/services/supplier/deployment.yaml`
- `deploy/kubernetes/k8s/services/reporting/deployment.yaml` (verified only; no DB)
- `deploy/kubernetes/k8s/gateway/deployment.yaml` (verified only)

**Fix:**

- Standardized the Keycloak contract: realm `inventory-realm`, client `inventory-client`, admin client `inventory-admin-client`, audience `inventory-app`, public issuer `https://auth.example.com/realms/inventory-realm`.
- Set `KEYCLOAK_BASE_URL` to the cluster Service, `RABBITMQ_HOST` to `rabbitmq.infra.svc.cluster.local`, and service URLs to the `services` namespace.
- Added `AUTH_DB_PASSWORD` and `ConnectionStrings__AuthDb` to the Auth Deployment (removed in Revision 2; the service is Keycloak-only — see INF-19).
- Switched every .NET service to its own `*_DB_PASSWORD` key and its own role; switched Procurement to `procurement_service` and the Helm PostgreSQL DNS name.
- Kept `services-secrets` and `services-configmap` in the `services` namespace.

**Validation:**

- The ConfigMap keys referenced by the Deployments all exist.
- The Secret keys referenced by the Deployments exist in the committed `*.example.yaml` contract.
- Application code confirms `ConnectionStrings__Products`, `ConnectionStrings__Inventory`, `ConnectionStrings__Suppliers`, `ConnectionStrings__Notifications`, `Keycloak__*`, `RabbitMq__*`, `Notification__*`, and Procurement's `SPRING_DATASOURCE_*`/`KEYCLOAK_*` names. `ConnectionStrings__AuthDb` was removed in Revision 2; the Auth Service has no database.
- Reporting was verified as stateless (no database).

**Remaining issue:** The pre-existing uncommitted `services-secrets.yaml` still contains the old `POSTGRES_PASSWORD` key and lacks the per-service keys. It must be recreated from the new template.

**Deployment prerequisite:** Recreate `services-secrets`; do not reuse the old local payload.

---

## INF-08 — Duplicate raw and Helm infrastructure

**Original finding (confirmed):**  
Raw manifests under `deploy/kubernetes/k8s/infra/` defined PostgreSQL, RabbitMQ, and Keycloak alongside the Helm releases. The raw PostgreSQL Service was named `postgres`, while the Helm Service is `postgresql`; both would own the same component and disagree on credentials and initialization.

**Files changed:**

- Moved `deploy/kubernetes/k8s/infra/postgres/`, `rabbitmq/`, and `keycloak/` to `deploy/kubernetes/legacy/raw-infra/`.
- Added `deploy/kubernetes/legacy/raw-infra/README.md`.
- Kept only `deploy/kubernetes/k8s/infra/postgres-provision/` under the active raw path.

**Fix:** Helm is authoritative for PostgreSQL, RabbitMQ, and Keycloak. Raw manifests are authoritative only for the application services and gateway. The legacy directory is explicitly excluded from Argo CD sources.

**Validation:** The active `deploy/kubernetes/k8s` tree contains only the postgres-provision Job/ConfigMap plus application/gateway manifests. The Argo CD Application does not reference `legacy/`.

**Remaining issue:** The legacy files are still in the repository as reference. They must not be applied. The audit report and `legacy/raw-infra/README.md` state this.

**Deployment prerequisite:** Do not run a recursive `kubectl apply` over `deploy/kubernetes`; use the documented paths.

---

## INF-09 — Argo CD Application paths and destination

**Original finding (confirmed):**  
`deploy/argocd/application.yaml` pointed at `deploy/namespaces`, `deploy/configmaps`, `deploy/k8s`, and `deploy/secrets`, none of which exist in the current layout. It also used `namespace: default` and included a secrets source that is intentionally not in Git.

**Files changed:**

- `deploy/argocd/application.yaml`
- `deploy/kubernetes/resources/namespaces/*.yaml` (sync-wave annotations)
- `deploy/kubernetes/resources/configs/*.yaml` (sync-wave annotations)
- `deploy/kubernetes/resources/ingress/*.yaml` (sync-wave annotations)

**Fix:** Sources now point at the real paths:

1. `deploy/kubernetes/resources/namespaces`
2. `deploy/kubernetes/resources/configs`
3. `deploy/kubernetes/k8s`
4. `deploy/kubernetes/resources/ingress`

The Application lives in `argocd` and uses destination namespace `argocd`. Secrets are not a sync source; they are created out-of-band. Sync waves order namespaces (`-2`), ConfigMaps (`-1`), workloads (`0`), and Ingresses (`2`).

**Validation:**

- YAML parses.
- All four source paths exist.
- Helm releases are documented as external to Argo CD; Argo CD does not claim ownership of Helm release state.

**Remaining issue:** The repository URL is hardcoded to `https://github.com/Omarioooo/depi_gb.git` and branch `infra`; change both if the deployment uses a different fork/branch.

**Deployment prerequisite:** Install the Helm releases first, then apply the Application once. The `postgres-provision` Job must complete before Keycloak starts.

---

## INF-10 — Ingress, backend ports, hosts, and TLS

**Original finding (confirmed):**  
Ingress backend ports were not verified against the Helm-rendered Services. The Keycloak issuer, Keycloak `KC_HOSTNAME`, `services-configmap`, and the Ingress host were not guaranteed to align. No certificate resolver or TLS Secret existed, while HTTP was redirected to HTTPS.

**Files changed:**

- `deploy/kubernetes/resources/ingress/argocd-ingress.yaml`
- `deploy/kubernetes/resources/ingress/jenkins-ingress.yaml`
- `deploy/kubernetes/resources/ingress/keycloak-ingress.yaml`
- `deploy/kubernetes/resources/ingress/rabbitmq-ingress.yaml`
- `deploy/kubernetes/resources/ingress/README.md`
- `deploy/kubernetes/k8s/gateway/ingress.yaml` (reviewed; catch-all remains)

**Fix/verification:**

| Ingress | Host | Backend | Rendered Service |
| --- | --- | --- | --- |
| `argocd` | `argocd.local` | `argocd/argocd-server:80` | ClusterIP, port 80 |
| `jenkins` | `jenkins.example.com` | `infra/jenkins:8080` | ClusterIP, port 8080 |
| `keycloak` | `auth.example.com` | `infra/keycloak:80` | ClusterIP, port 80 |
| `rabbitmq` | `rabbitmq.example.com` | `infra/rabbitmq:15672` | ClusterIP, management port 15672 |
| `gateway` | catch-all | `services/gateway:8080` | ClusterIP, port 8080 |

All Ingresses use `ingressClassName: traefik`. PostgreSQL 5432 and RabbitMQ AMQP 5672 have no Ingress.

**Validation:**

- All four backend host/port triples resolve against the Helm-rendered Services.
- Traefik renders one IngressClass named `traefik`, `isDefaultClass: false`.
- Traefik's dashboard is disabled (`api.dashboard=false` and dashboard IngressRoute disabled), and the dashboard port is not exposed.

**Remaining issue:** TLS is not configured. Traefik redirects `web` to `websecure`, but the Ingresses have no `tls` block, so HTTPS routes do not exist yet. Placeholder hosts do not resolve.

**Deployment prerequisite:** Choose cert-manager or a pre-created `kubernetes.io/tls` Secret, replace all placeholder hosts consistently, add `tls` blocks, and provide a certificate resolver or Secret name. Do not deploy this to a public network over plain HTTP.

---

## INF-11 — Secret names, keys, and Git ignore rules

**Original finding (confirmed):**  
The repository used legacy `infra-secrets`/`depi-secrets` names and a shared `POSTGRES_PASSWORD`. Helm charts and the new Deployments require component-specific Secrets. The real `deploy/kubernetes/resources/secrets/*.yaml` payloads were not ignored by Git.

**Files changed:**

- `deploy/kubernetes/resources/secrets/postgresql-secret.example.yaml`
- `deploy/kubernetes/resources/secrets/rabbitmq-secret.example.yaml`
- `deploy/kubernetes/resources/secrets/keycloak-secret.example.yaml`
- `deploy/kubernetes/resources/secrets/jenkins-admin-secret.example.yaml`
- `deploy/kubernetes/resources/secrets/services-secrets.example.yaml`
- `deploy/kubernetes/resources/secrets/README.md`
- `deploy/kubernetes/resources/secrets/postgresql-secret.yaml` (local, git-ignored, mode `0600`)
- `deploy/kubernetes/resources/secrets/rabbitmq-secret.yaml` (local, git-ignored, mode `0600`)
- `deploy/kubernetes/resources/secrets/keycloak-secret.yaml` (local, git-ignored, mode `0600`)
- `deploy/kubernetes/resources/secrets/jenkins-admin-secret.yaml` (local, git-ignored, mode `0600`)
- `deploy/kubernetes/resources/secrets/services-secrets.yaml` (local, git-ignored, mode `0600`)
- `.gitignore`
- `.env.example` (scope comment only)

**Fix:** Standardized on the four infra Secrets plus `services-secrets`, each in the consuming namespace, with the exact keys the charts/Deployments read. Added `.gitignore` rules that ignore real `*.yaml`/`*.yml` payloads but keep `*.example.yaml`/`*.example.yml`. The existing broad `**/secrets.yaml` and `**/secret.yaml` rules would also have dropped vendored Helm chart templates with those names, so the Helm template paths are explicitly negated. The five real payloads were created locally, chmod `0600`, and populated from `.env` for every credential that existed there: `POSTGRES_PASSWORD`, `PRODUCT_DB_PASSWORD`, `INVENTORY_DB_PASSWORD`, `KEYCLOAK_DB_PASSWORD`, `KEYCLOAK_ADMIN_PASSWORD`, `RABBITMQ_PASSWORD`, `KEYCLOAK_CLIENT_SECRET`, and `KEYCLOAK_ADMIN_CLIENT_SECRET`. `.env` was read only and not modified.

**Validation:**

- `git check-ignore` confirms real `infra-secrets.yaml` / `services-secrets.yaml` are ignored and all `*.example.yaml` templates are trackable.
- The vendored Helm `templates/secrets.yaml` and `templates/secret.yaml` files are trackable again.
- The example keys match the chart values and Deployment `secretKeyRef` keys.
- All five real payloads parse as YAML and have mode `0600`.
- Required key sets match the chart, `postgres-provision`, Deployment, and Ansible references. No ConfigMap or Secret reference is missing.
- The twelve `.env`-sourced keys compare equal to their Kubernetes copies without printing values.
- Shared pair comparisons pass: per-service DB passwords match across `postgresql-secret` and `services-secrets`, `keycloak-db-password` matches `database-password`, and RabbitMQ matches across `rabbitmq-secret` and `services-secrets`. Four auth/procurement/notification/supplier pairs and the Jenkins password remain `CHANGE_ME` on both sides because no source value was available.

> **Revision 2:** the auth pair was removed and the procurement/notification/supplier pairs were synchronized from the existing `services-secrets` values; the real Secrets now contain no `CHANGE_ME` placeholder (INF-19, INF-20).

**Original remaining issue (superseded by Revision 2):** `postgresql-secret`, `services-secrets`, and `jenkins-admin-secret` still contain `CHANGE_ME` for keys with no source in `.env`: `auth-db-password`, `procurement-db-password`, `notification-db-password`, `supplier-db-password`, their four `services-secrets` counterparts, and `jenkins-admin-password`. The encrypted Ansible Vault could not be read without its password, so those values were not invented or replaced. The ignored `infra-secrets.yaml` remains an obsolete legacy payload and is not referenced. The local `.env` RabbitMQ username differs from the Kubernetes `depi` contract; `.env` was left unchanged for Docker Compose. The migrated Keycloak admin and RabbitMQ passwords are short/default-like and identical; they were preserved as required and should be rotated before non-local use. Kubernetes Secrets are namespace-scoped, so the per-service DB passwords intentionally exist in both `infra` and `services`; production should use External Secrets Operator.

**Current status (Revision 2):** The auth pair was removed; the procurement/notification/supplier pairs were synchronized from the existing `services-secrets` values. The five real Secrets contain no `CHANGE_ME` placeholder, and every readable credential pair compares equal. Ansible Vault could not be read, so Vault-to-Secret equality remains unverified (INF-19, INF-20, INF-22). The RabbitMQ username mismatch is tracked as INF-24.

**Manual action:** Align the Ansible Vault values with the Kubernetes Secrets; never generate replacements unless that is an explicit decision. Keep the per-service passwords identical in `postgresql-secret` and `services-secrets`. Never commit or print the real payloads. Do not reuse `infra-secrets.yaml`.

**Deployment prerequisite:** All five Secrets must exist before the charts/Deployments start. The local payloads exist and contain no placeholders, but the Vault copy still needs manual verification before treating the deployment as secure.

---

## INF-12 — Ansible PostgreSQL coverage

**Original finding (confirmed):**  
`ansible/roles/postgres/defaults/main.yml` defined only `product_db`, `inventory_db`, and `keycloak_db`. `auth_db`, `procurement_db`, `notification_db`, and `supplier_db` were missing, so the playbook could not provision the databases used by the services.

**Files changed:**

- `ansible/roles/postgres/defaults/main.yml`
- `ansible/README.md`

**Fix:** Added `auth_db`/`auth_service`, `procurement_db`/`procurement_service`, `notification_db`/`notification_service`, and `supplier_db`/`supplier_service` with the matching Vault variables. The role's existing tasks already create users, databases, and verify connectivity for every list entry.

> **Revision 2:** the `auth_db` entry was removed; the final list is Product, Inventory, Procurement, Notification, Supplier, and Keycloak (INF-19).

**Validation:**

- YAML parses.
- `ansible-lint roles/postgres` passes with 0 failures/warnings.
- Role SQL is unchanged and loops over the complete list.

**Remaining issue:** The encrypted `ansible/vault/database.yml` must contain the three new procurement/notification/supplier keys; the obsolete auth key must not be present. It cannot be edited without the Vault password.

**Manual action:** Add `vault_procurement_db_password`, `vault_notification_db_password`, and `vault_supplier_db_password` to `ansible/vault/database.yml` with `ansible-vault edit`, and remove `vault_auth_db_password` if it exists.

**Deployment prerequisite:** Run `ansible-playbook playbooks/postgres.yml --ask-vault-pass` only when the target PostgreSQL instance is the intended one. Do not run it against production without approval.

---

## INF-13 — Missing `manager` realm role

**Original finding (confirmed):**  
The application role model is `manager`, `staff`, `system_administrator` (`backend/shared/DepiGb.Shared/AuthExtensions.cs` and `KeycloakAuthService.Domain/Common/DefaultRoles.cs`). Ansible provisioned only `staff` and `system_administrator`.

**Files changed:**

- `ansible/roles/keycloak/defaults/main.yml`
- `ansible/README.md`

**Fix:** Added `manager` to `keycloak_realm_roles`.

**Validation:**

- YAML parses.
- `ansible-lint roles/keycloak/defaults/main.yml` passes.

**Remaining issue:** The role has not been applied to any Keycloak instance; the running realm must be reconciled by running the playbook or applying the equivalent realm update.

**Deployment prerequisite:** Run the Keycloak playbook (or an equivalent reviewed job) against the target realm.

---

## INF-14 — `.env.example` issuer drift

**Original finding (confirmed):**  
`.env` had `KEYCLOAK_ISSUER` but `.env.example` did not. The application reads `Keycloak:Issuer` for token validation, and Compose composes the same value from `KEYCLOAK_PUBLIC_URL` + realm.

**Files changed:**

- `.env.example`

**Fix:** Documented `KEYCLOAK_ISSUER=http://localhost:8180/realms/inventory-realm` with the requirement that it match Keycloak's public hostname and the Kubernetes `Keycloak__Issuer`.

**Validation:** The key is present in both `.env` and `.env.example`; `.env` remains git-ignored and mode `600`.

**Remaining issue:** `.env` still lacks `AUTH_DB_*` (and the other newer service database keys) even though `.env.example` defines `AUTH_DB_*`. This is a local Compose issue, not a Kubernetes issue.

**Manual action:** Reconcile `.env` and `.env.example` before using the Compose auth service.

---

## INF-15 — Documentation drift

**Original finding (confirmed):**  
`documentation/file-structure.md` described `deploy/k8s`, `deploy/namespaces`, `deploy/configmaps`, `deploy/secrets`, raw PostgreSQL/RabbitMQ/Keycloak manifests, and an `infra/ansible` path that do not match the actual repository (`ansible/`, `deploy/kubernetes/`). It also described a raw `postgres-init.yaml` that never existed.

**Files changed:**

- `documentation/file-structure.md` (Kubernetes section and deliverables map)
- `deploy/kubernetes/README.md` (new authoritative deployment guide)
- `deploy/kubernetes/resources/ingress/README.md`
- `deploy/kubernetes/legacy/raw-infra/README.md`
- `deploy/kubernetes/resources/secrets/README.md`

**Fix:** Updated the deploy/file-structure section to the actual layout, documented the authoritative method per component, the install order, TLS prerequisites, secret pairing, and the legacy exclusion. The Ansible section of `file-structure.md` still describes the long-term target (`infra/ansible`) rather than the current `ansible/` directory; that broader documentation rewrite was not attempted.

**Validation:** The paths in the updated deploy section exist. The audit report records the remaining Ansible documentation drift.

**Remaining issue:** Other documents (`README.md`, `documentation/file-structure.md` infrastructure section) still contain stale stack/path claims. They should be reconciled in a documentation-only change.

**Deployment prerequisite:** None; documentation only.

---

## INF-16 — `ansible-lint` configuration

**Original finding (confirmed):**  
`ansible/.ansible-lint` contained only `---`, which parses as `null`. Current `ansible-lint` rejects it with `$ None is not of type 'object'` before linting any role.

**Files changed:**

- `ansible/.ansible-lint`

**Fix:** Replaced the null document with an empty mapping (`{}`) and a comment.

**Validation:**

- `ansible-lint roles/postgres` passes with 0 failures/warnings.
- `ansible-lint roles/keycloak/defaults/main.yml` passes.
- `ansible-lint roles/keycloak` still reports pre-existing style issues in `admin_client_roles.yml`, `admin_tokens.yml`, `auth_env.yml`, `clients.yml`, `main.yml`, `realms.yml`, and `users.yml`: missing final newlines, a trailing space, line length, and `var-naming[no-role-prefix]`.

**Remaining issue:** The keycloak role does not pass full lint. These are pre-existing style findings, not runtime errors, and were not changed to keep the remediation scoped.

**Deployment prerequisite:** Run `ansible-lint` with the Vault password before merging broader Ansible changes.

---

## INF-17 — Docker Compose uses the PostgreSQL superuser

**Original finding (confirmed):**  
`docker-compose.yml` builds every .NET connection string with `Username=${POSTGRES_USER}` / `Password=${POSTGRES_PASSWORD}` (the PostgreSQL admin). The Auth Service is Keycloak-only and has no local database, so it has no `ConnectionStrings__AuthDb` either. This contradicts the per-service role model and the Ansible provisioning role.

**Files changed:** None. This is local Compose, outside the Kubernetes/Helm/GitOps remediation scope. `.env` and `.env.example` now contain the complete `*_DB_NAME`/`*_DB_USER`/`*_DB_PASSWORD` contract for the six services, so a Compose switch is no longer blocked by missing keys.

**Fix:** Not applied. Changing it requires deciding how local database roles are provisioned.

**Validation:** Static inspection of `docker-compose.yml` confirms the admin user is used; the auth service has no database environment.

**Remaining issue:** Local Compose does not exercise the same least-privilege database path as Kubernetes. This is a local-development gap, not a Kubernetes blocker; the auth service no longer needs a database.

**Manual action:** Open a separate change for Compose: switch each service to its own `*_DB_USER`/`*_DB_PASSWORD`. Do not re-add an Auth database.

---

## INF-18 — Traefik review

**Original finding:** Traefik was the existing install and had to remain the only external entry point, with the dashboard disabled and app backends ClusterIP.

**Files changed:**

- `deploy/kubernetes/helm/traefik/values.yaml` (restored upstream defaults)
- `deploy/kubernetes/helm/traefik/values-k8s.yaml`

**Fix:** Kept a single Deployment, a LoadBalancer Service, `providers.kubernetesCRD` and `providers.kubernetesIngress` enabled, one non-default IngressClass named `traefik`, HTTP→HTTPS redirect, dashboard disabled, and dashboard IngressRoute disabled. No PostgreSQL/AMQP port was exposed.

**Validation:**

- Traefik lint and template passed.
- Render shows `--api.dashboard=false`, `--entryPoints.web.http.redirections.entryPoint.to=:443`, `--entryPoints.web.http.redirections.entryPoint.permanent=true`, and `IngressClass/traefik` with `is-default-class: "false"`.
- Render has no dashboard IngressRoute.

**Remaining issue:** HTTP→HTTPS is enabled but no TLS certificate resolver/Secret exists (same blocker as INF-10). The LoadBalancer Service needs a cluster implementation.

**Deployment prerequisite:** Install a LoadBalancer implementation or change `service.spec.type`; provide TLS.

---

## Revision 2 — Ansible database provisioning and credential audit

**Date:** 2026-12-07  
**Scope:** `ansible/`, `deploy/kubernetes/k8s/infra/postgres-provision/`, the service Deployments, ConfigMaps, Kubernetes Secrets, `.env`/`.env.example`, and the Auth Service persistence code.  
**Method:** Static review plus local validation. No playbook, provisioning Job, `kubectl apply`, Helm deployment, migration, or live-cluster mutation was run.

### INF-19 — Obsolete Auth database removed (Critical, Completed)

**Confirmed:** The Auth Service is Keycloak-only at HEAD. `Program.cs` does not register a DbContext, `docker-compose.yml` gives the auth service no database environment, and the service README states it needs no database. The service is Keycloak-backed and stores no local user profile.

Despite that, `auth_db` was still present in `ansible/roles/postgres/defaults/main.yml`, the `postgres-provision` ConfigMap/Job, `postgresql-secret.example.yaml`, `services-secrets.example.yaml`, and the auth Deployment. The real `postgresql-secret` had no `auth-db-password` key and the real `services-secrets` had no `AUTH_DB_PASSWORD`, so both the Job and the auth pod referenced Secret keys that did not exist.

**Fix:** Removed `auth_db` from Ansible and the provisioning Job, removed the Auth DB environment from the auth Deployment, removed the obsolete keys from the example Secrets, and removed `AUTH_DB_*` from `.env.example` and `.env`. The auth Deployment now has only its Keycloak settings.

**Validation:** The Job's `provision.sh` passes `sh -n`; the ConfigMap/Secret references resolve; no `auth_db`/`auth-db`/`AUTH_DB` reference remains in the active provisioning, manifests, or `.env` files. The Auth API builds successfully after the cleanup (0 warnings, 0 errors).

### INF-20 — Per-service DB passwords disagreed across namespaces (High, Completed)

**Confirmed:** `postgresql-secret` had `CHANGE_ME` for the procurement, notification, and supplier passwords, while `services-secrets` already contained the real values. Because the Job re-applies the `postgresql-secret` values, running it would have overwritten the working passwords with `CHANGE_ME` and broken those three services.

**Fix:** Copied the existing `services-secrets` values into the matching `postgresql-secret` keys and into `.env`. No credential was generated or replaced; the only real value was propagated to the namespace that was missing it.

**Validation:** All readable pairs now compare equal: `.env` → `postgresql-secret`, `postgresql-secret` → `services-secrets`, and the Keycloak pairs listed below. No `CHANGE_ME` placeholder remains in the five real Secrets.

### INF-21 — Provisioning identifiers centralized (Medium, Completed)

**Confirmed:** `provision.sh` hardcoded every database and role name. The Job now reads non-secret identifiers from `infra-configmap` and passwords only from `postgresql-secret`.

**Fix:** Added `*_DB_NAME` / `*_DB_USER` keys to `infra-configmap`, changed the script to `provision_database "$PRODUCT_DB_NAME" "$PRODUCT_DB_USER" "$PRODUCT_DB_PASSWORD"` for the six services, and added the matching `configMapKeyRef` entries to the Job. Ansible keeps only Vault-backed password expressions; no literal password value exists in the role.

### INF-22 — Keycloak credential synchronization (Medium, Partially completed)

**Confirmed:** The Keycloak admin password, Keycloak database password, and both client secrets already matched across `.env`, `keycloak-secret`, `services-secrets`, and `postgresql-secret` where a readable copy exists. No value was changed.

**Remaining:** `ansible/vault/database.yml` and `ansible/vault/keycloak.yml` are encrypted and no Vault password was available. Vault-to-Secret equality is therefore unverified; the manual steps are listed below.

### INF-23 — Dead Auth DB code and documentation drift (Medium, Completed)

**Confirmed:** Merge `54b55ac` reintroduced files from the removed Auth persistence layer: `DatabaseExtension.cs` referenced a missing `AuthDbContext`, `UserRepository.cs` was empty, and the EF migrations remained. The API project no longer referenced EF Core, so this was dead, uncompilable code.

**Fix:** Deleted `DatabaseExtension.cs`, `ReposExtension.cs`, `IUserRepository.cs`, the empty `UserRepository.cs`, and the five migration files. Updated the root README, the Auth Service README, `deploy/kubernetes/README.md`, and this report to describe the Keycloak-only design. Added `deploy/kubernetes/resources/secrets/README.md` (previously referenced but missing).

**Validation:** `dotnet build KeycloakAuthService.API.csproj` succeeds with 0 warnings and 0 errors.

### INF-24 — RabbitMQ username mismatch (High, Partially completed)

**Original finding (confirmed):** The RabbitMQ Helm release created a chart-managed user, while `.env`, `.env.example`, and `services-secrets` contained a different application username. The passwords matched, but the username did not, so Inventory and Notification messaging would fail authentication.

**Original fix:** Not applied. This was outside the PostgreSQL/Keycloak credential scope and required choosing one authoritative username.

> **Revision 3:** `admin` is now the authoritative username in the repository:
> `deploy/kubernetes/helm/rabbitmq/values-k8s.yaml` sets `auth.username: admin`,
> `services-secrets.example.yaml` and `.env.example` use `RABBITMQ_USER=admin`,
> and `scripts/check-kubernetes-secrets.sh` rejects any other value. The local
> `services-secrets.yaml` already used `admin`.

**Remaining:** The repository contract is aligned, but a live cluster was not
reachable for this revision, so it is unverified whether an existing RabbitMQ
broker/volume still carries only the old `depi` user and whether the `admin` user
was ever created. The chart's `RABBITMQ_DEFAULT_USER` only affects a fresh
initialization; it does not rename an existing user.

**Manual action:** After a read-only preflight and backup, verify that `admin`
exists in the broker with the required vhost permissions (or migrate the old
user), then restart the Inventory and Notification consumers. Do not assume the
Kubernetes Secret keys prove broker-side authentication.

### Credential contract status

Values were compared without printing them. “EQUAL” means the readable copies match; “UNVERIFIED” means the copy is encrypted or unavailable.

| Pair | Result |
| --- | --- |
| `.env` PostgreSQL admin password ↔ `postgresql-secret.postgres-password` | EQUAL |
| `.env` ↔ `postgresql-secret` for the six service DB passwords | EQUAL |
| `postgresql-secret` ↔ `services-secrets` for the five application DB passwords | EQUAL |
| `postgresql-secret.keycloak-db-password` ↔ `keycloak-secret.database-password` | EQUAL |
| `.env` Keycloak admin password ↔ `keycloak-secret.admin-password` | EQUAL |
| `.env` Keycloak client secret ↔ `services-secrets.KEYCLOAK_CLIENT_SECRET` | EQUAL |
| `.env` Keycloak admin client secret ↔ `services-secrets.KEYCLOAK_ADMIN_CLIENT_SECRET` | EQUAL |
| `.env` RabbitMQ password ↔ `services-secrets` and `rabbitmq-secret` | EQUAL |
| Ansible Vault DB/Keycloak values ↔ the Kubernetes Secrets | UNVERIFIED |

### Validation performed for this revision

| Check | Result |
| --- | --- |
| YAML parse of the modified Ansible and Kubernetes files | 11 files, 0 errors |
| `ansible-lint roles/postgres` | Passed, 0 failures/warnings |
| `sh -n` on the extracted `provision.sh` | Passed |
| ConfigMap/Secret references in the raw manifests | All resolve |
| `.env` and `.env.example` key sets | Identical; no `AUTH_DB_*` keys |
| Credential equality checks (readable sources) | All EQUAL |
| `CHANGE_ME` placeholders in the five real Secrets | None |
| Auth API `dotnet build` | Succeeded, 0 warnings/errors |
| `git diff --check` | Clean |
| Ansible Vault decryption | Not attempted; no Vault password available |
| Playbooks / provisioning Job / `kubectl` / Helm | Not executed (per scope) |

### Manual actions

1. **Ansible Vault:** remove `vault_auth_db_password` if it exists, add/verify `vault_procurement_db_password`, `vault_notification_db_password`, and `vault_supplier_db_password`, and align every Vault value with the Kubernetes Secrets. The Vault files cannot be edited without the Vault password.
2. **RabbitMQ username:** the repository now uses `admin` consistently (INF-24); verify the live broker user and migrate any existing `depi` user after backing up the PVC.
3. **Keycloak realm:** run the Ansible `keycloak` role against the target instance when available; copy the generated client secrets into `services-secrets`. Do not print them.
4. **Docker Compose:** still uses the PostgreSQL admin user (INF-17). `.env` now has the complete per-service key set, so a separate least-privilege Compose change is possible.
5. **Jenkins admin password:** remains externally managed; no source is committed.

---

## Deployment prerequisites (consolidated)

1. **Hostnames and TLS** — Replace `argocd.local`, `auth.example.com`, `jenkins.example.com`, and `rabbitmq.example.com` consistently. Add `tls` blocks to the Ingresses and either a cert-manager resolver or a pre-created TLS Secret. Until then HTTPS routes do not exist.
2. **Secrets** — The five payloads exist locally with mode `0600`, populated from `.env` and the sibling namespace copy. No `CHANGE_ME` placeholder remains. Keep each per-service password identical across `postgresql-secret` and `services-secrets`; the readable copies currently match.
3. **Ansible Vault** — Remove `vault_auth_db_password` if present, add/verify the procurement/notification/supplier database keys, and align every Vault value with the Kubernetes Secrets. The Vault password is required; it was not available during this audit, so Vault-to-Secret equality is unverified.
4. **RabbitMQ username and data** — The repository uses `admin` consistently (INF-24) and the chart is CloudPirates `0.21.34` with Secret keys `password`/`erlang-cookie` (INF-05). Before any in-place upgrade, verify the existing StatefulSet immutable fields, PVC layout, Erlang cookie, and broker user, and take a verified backup. The old Bitnami mount path differs from CloudPirates, so PVC reuse is not proven safe.
5. **Keycloak realm** — The Helm chart only bootstraps the master admin. Run the Ansible `keycloak` role against the in-cluster Keycloak (port-forward documented in `deploy/kubernetes/README.md`) to create `inventory-realm`, both clients, the audience mapper, and the `manager`/`staff`/`system_administrator` roles. Copy the generated client secrets into `services-secrets`.
6. **Storage** — PostgreSQL, RabbitMQ, and Jenkins request `storageClass: standard`; change it if the cluster uses a different class.
7. **Images** — Application Deployments use `:local` images and `imagePullPolicy: Never`. Build/load them on the target nodes (kind/Minikube) or replace them with registry images for a real cluster.
8. **LoadBalancer** — The Traefik Service is `LoadBalancer`; provide an implementation or change the Service type.
9. **GitOps source** — The Argo CD Application points at `Omarioooo/depi_gb` branch `infra`; adjust if the deployment uses another repository or branch.
10. **Stale local Secret** — `infra-secrets.yaml` is obsolete and must not be applied or reused. `services-secrets.yaml` is now the current payload; do not confuse it with the old legacy file.
11. **Provisioning order** — Apply `infra-configmap` before the `postgres-provision` Job; the Job now reads the database and role names from it.

## Validation performed

| Check | Result |
| --- | --- |
| Upstream `values.yaml` identity | All five restored files byte-identical to upstream |
| `helm lint` (argocd, keycloak, postgresql, rabbitmq, jenkins, traefik) | 6/6 passed |
| `helm template` (same six charts) | 6/6 succeeded |
| YAML parse of raw manifests, ConfigMaps, values files, Ansible defaults | 52 files parsed, 0 errors |
| ConfigMap key references in Deployments/Job | All resolve |
| Secret key references | All Deployment/Job/Helm references resolve |
| Local Secret payloads | Populated from `.env` and the sibling namespace copy; mode `0600`; git-ignored; no `CHANGE_ME` placeholders |
| Shared Secret values | All readable pairs compare equal (six DB passwords, Keycloak DB/admin/client secrets, RabbitMQ); Ansible Vault remains unverified |
| Ingress backend host/port | 4/4 resolve to rendered Helm Services |
| PostgreSQL provisioning script | `sh -n` passed; identifiers now come from `infra-configmap` |
| `git check-ignore` | Real Secrets ignored; examples trackable |
| `ansible-lint roles/postgres` | Passed |
| `ansible-lint roles/keycloak/defaults/main.yml` | Passed |
| `ansible-lint roles/keycloak` (full role) | Pre-existing style findings remain |
| Auth API build (`dotnet build`) | Succeeded, 0 warnings/errors after removing dead Auth DB code |
| Auth tests (`dotnet test`) | 80/81 passed; one pre-existing failure `Admin_endpoint_without_admin_role_returns_403_envelope`, reproduced independently of this change, left unchanged |
| `.env` / `.env.example` parity | Key sets identical; no `AUTH_DB_*` keys |
| Revision 2 YAML parse | 11 modified files parsed, 0 errors |
| Revision 2 `git diff --check` | Clean |
| Live cluster / Helm install / Ansible execution | Not run (read-only audit) |

## Files changed (summary)

- `.env.example`, `.gitignore`; `.env` (local, git-ignored)
- `README.md`
- `ansible/.ansible-lint`, `ansible/README.md`
- `ansible/roles/postgres/defaults/main.yml`
- `ansible/roles/keycloak/defaults/main.yml`
- `backend/services/KeycloakAuthService/README.md`
- Deleted dead Auth DB code:
  - `KeycloakAuthService.API/Extensions/DatabaseExtension.cs`
  - `KeycloakAuthService.API/Extensions/ReposExtension.cs`
  - `KeycloakAuthService.Application/Interfaces/IUserRepository.cs`
  - `KeycloakAuthService.Infrastructure/Persistence/UserRepository.cs`
  - the five `KeycloakAuthService.Infrastructure/Persistence/Migrations/*` files
- `deploy/argocd/application.yaml`
- `deploy/kubernetes/README.md`
- `deploy/kubernetes/helm/{keycloak,postgresql,rabbitmq,jenkins,traefik}/values.yaml` (restored upstream)
- `deploy/kubernetes/helm/{keycloak,postgresql,rabbitmq,jenkins,traefik}/values-k8s.yaml` (new)
- `deploy/kubernetes/helm/argocd/values.yaml`
- `deploy/kubernetes/resources/configs/*`
- `deploy/kubernetes/resources/ingress/*`
- `deploy/kubernetes/resources/namespaces/*` (sync-wave annotations)
- `deploy/kubernetes/resources/secrets/*` (templates, README, and local git-ignored payloads)
- `deploy/kubernetes/k8s/services/*/deployment.yaml`
- Removed `deploy/kubernetes/k8s/infra/postgres-provision/*`
- `deploy/kubernetes/legacy/raw-infra/*`
- `documentation/file-structure.md` (Kubernetes section)
- `docs/infrastructure-audit-report.md` (this file)
