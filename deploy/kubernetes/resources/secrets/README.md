# Kubernetes Secrets

The `*.example.yaml` files in this directory are the committed templates. The
real `*.yaml` payloads are git-ignored and must never be committed. All real
files must stay mode `0600`.

Secrets are namespace-scoped. PostgreSQL and Keycloak read their credentials
from `infra`; the application Deployments read their copies from `services`.
The same per-service database password therefore exists in both namespaces.

## Key contract

### `postgresql-secret` (`infra`)

Read by the PostgreSQL Helm chart. Per-service passwords must match their
`services-secrets` copies and Ansible provisioning sources.

| Key | Consumer |
| --- | --- |
| `postgres-password` | Helm chart admin password + matching Ansible admin password |
| `product-db-password` | `PRODUCT_DB_PASSWORD` + matching Ansible `vault_product_db_password` |
| `inventory-db-password` | `INVENTORY_DB_PASSWORD` + matching Ansible `vault_inventory_db_password` |
| `procurement-db-password` | `PROCUREMENT_DB_PASSWORD` + matching Ansible `vault_procurement_db_password` |
| `notification-db-password` | `NOTIFICATION_DB_PASSWORD` + matching Ansible `vault_notification_db_password` |
| `supplier-db-password` | `SUPPLIER_DB_PASSWORD` + matching Ansible `vault_supplier_db_password` |
| `keycloak-db-password` | `keycloak-secret.database-password` + matching Ansible `vault_keycloak_db_password` |

Ansible `postgres-provision-with-port-forward` uses encrypted Ansible Vault
passwords, not payloads copied into Git. Database + role names remain unchanged.
No PostgreSQL PVCs or data are reset.

### `keycloak-secret` (`infra`)

Read by the Keycloak Helm chart.

| Key | Consumer |
| --- | --- |
| `admin-password` | Keycloak bootstrap administrator |
| `database-password` | Keycloak external database login |

`database-password` must be identical to
`postgresql-secret.keycloak-db-password`.

### `services-secrets` (`services`)

Read by the application Deployments.

| Key | Consumer |
| --- | --- |
| `PRODUCT_DB_PASSWORD` | Product Service |
| `INVENTORY_DB_PASSWORD` | Inventory Service |
| `PROCUREMENT_DB_PASSWORD` | Procurement Service |
| `NOTIFICATION_DB_PASSWORD` | Notification Service |
| `SUPPLIER_DB_PASSWORD` | Supplier Service |
| `RABBITMQ_USER` | Inventory and Notification services |
| `RABBITMQ_PASSWORD` | Inventory and Notification services |

Each `*_DB_PASSWORD` must match the corresponding
`postgresql-secret.<service>-db-password`.

Keycloak client secrets are **not** part of this Secret; see
`keycloak-client-secrets` below.

### `keycloak-client-secrets` (`services`)

Owned and written by the Ansible `keycloak` role
(`roles/keycloak/tasks/kubernetes_secrets.yml`). Never created by `make prep`
and never committed. The role reads the secrets Keycloak generated for the
clients, writes them here, and restarts `auth-service` when a value changes.

| Key | Consumer |
| --- | --- |
| `KEYCLOAK_CLIENT_SECRET` | Auth Service (`inventory-client`) |
| `KEYCLOAK_ADMIN_CLIENT_SECRET` | Auth Service (`inventory-admin-client`) |

### `rabbitmq-secret` (`infra`)

Read by the CloudPirates RabbitMQ chart (`0.21.34`), which mounts it through
`auth.existingSecret: rabbitmq-secret`.

| Key | Consumer |
| --- | --- |
| `password` | RabbitMQ chart (`auth.existingPasswordKey`, `RABBITMQ_DEFAULT_PASS`) |
| `erlang-cookie` | RabbitMQ chart (`auth.existingErlangCookieKey`, `RABBITMQ_ERLANG_COOKIE`) |

`password` must match `services-secrets.RABBITMQ_PASSWORD`, and
`services-secrets.RABBITMQ_USER` must equal the chart username `admin`. The
`erlang-cookie` must match the cookie of any existing RabbitMQ data/PVC; the
chart writes it to `/var/lib/rabbitmq/.erlang.cookie` only when that file is
missing, so a mismatched pre-existing cookie is not overwritten.

The Secret keys only prove the Kubernetes-side contract. They do not prove that
the `admin` user exists inside an existing broker; verify that separately.

### `jenkins-admin-secret` (`infra`)

| Key | Consumer |
| --- | --- |
| `jenkins-admin-user` | Jenkins chart |
| `jenkins-admin-password` | Jenkins chart |

### `alertmanager-telegram-secret` (`monitoring`)

Consumed by native Alertmanager Telegram receiver `telegram`; mounted read-only
at `/etc/alertmanager/secrets/alertmanager-telegram-secret`.

| Key | Consumer |
| --- | --- |
| `bot-token` | `telegram_configs.bot_token_file` |
| `chat-id` | `telegram_configs.chat_id_file`; numeric ID for **DEPI Inventory Alerts** |

Committed template:
`deploy/kubernetes/resources/secrets/alertmanager-telegram-secret.example.yaml`.
Copy it to `alertmanager-telegram-secret.yaml`, `chmod 600`, replace every
`CHANGE_ME`, and leave the real file outside Git. The real `.yaml` payload is
covered by `deploy/kubernetes/resources/secrets/*.yml`/`*.yaml` ignore rules
(the corresponding `*.example.yaml` re-include rule applies only to examples).
`make prep`, or `make deploy-monitoring`, applies current real Secrets; repeated
application is idempotent. `kubectl`-only changes can be overwritten when
`make prep` runs again unless this real file is updated too. No other chart
resource creates `alertmanager-telegram-secret`. Real Telegram credentials must
never be committed or printed. Rotate by replacing `bot-token` and/or `chat-id`
in the real file, then rerun `make deploy-monitoring`.

### `monitoring-basic-auth.htpasswd` (not a Secret manifest)

A plain htpasswd file, not a Kubernetes YAML payload. `make deploy-monitoring`
passes it to Helm with `--set-file basicAuth.users=...`, and the monitoring chart
renders the `monitoring-basic-auth` Secret and Traefik Middleware in the
`monitoring` namespace. Prometheus and Alertmanager use it for BasicAuth.

- Create it once with `make monitoring-basic-auth`. The target prompts for the
  password, writes only its bcrypt hash, uses username `admin` by default
  (`MONITORING_BASIC_AUTH_USER`), sets mode `0600`, and refuses to overwrite an
  existing file.
- Default path: `deploy/kubernetes/resources/secrets/monitoring-basic-auth.htpasswd`.
  Override with `MONITORING_BASIC_AUTH_FILE=/secure/path`.
- Git-ignored by the `deploy/kubernetes/resources/secrets/*.htpasswd` rule. Never
  commit it.
- To rotate, delete the file deliberately, rerun `make monitoring-basic-auth`,
  then `make deploy-monitoring`.
- Helm stores the supplied hash in its release Secret in Kubernetes. The hash is
  a credential; treat release Secret read access in `monitoring` as sensitive.

## Source of truth

- PostgreSQL admin and per-service passwords: `ansible/vault/database.yml`.
- Keycloak bootstrap administrator password: `ansible/vault/keycloak.yml`.
- Keycloak client secrets: generated by Keycloak when the Ansible `keycloak`
  role creates the clients. The role writes them to
  `services/keycloak-client-secrets`; do not copy them into other Secrets or
  into Git.
- RabbitMQ and Jenkins passwords: externally managed; keep them in sync by hand
  until an external secret store is adopted.

For production, use External Secrets Operator or another external secret store
instead of copying payloads by hand.

## Manual checks

Never print the payloads. Compare only key presence and equality, for example:

```bash
# Key names only
kubectl -n infra get secret postgresql-secret -o jsonpath='{.data}' | jq 'keys'

# Equality check without printing values
test "$(kubectl -n infra get secret keycloak-secret -o jsonpath='{.data.database-password}')" \
  = "$(kubectl -n infra get secret postgresql-secret -o jsonpath='{.data.keycloak-db-password}')" \
  && echo equal || echo mismatch
```

The Auth Service is Keycloak-only. It has no `AUTH_DB_*` entry and no
`ConnectionStrings__AuthDb`; do not add one back unless the service gains a
local persistence requirement.
