# Ansible — PostgreSQL and Keycloak provisioning

This directory contains the Ansible automation for the services started by
Docker Compose. It does not install PostgreSQL or Keycloak, change their
containers, or start/restart services.

The `postgres` role:

- creates one login role per application service;
- creates one database per service, owned by that service role;
- verifies that each service role can connect to its own database.

It provisions Product, Inventory, Procurement, Notification, Supplier, and
Keycloak. The Auth Service is Keycloak-only and has no local database.

The `keycloak` role:

- creates or updates the `inventory-realm` realm;
- creates the realm roles and the two application clients;
- grants the admin API client its `realm-management` roles;
- reads the generated client secrets;
- syncs the runtime Auth Service settings into the untracked `.env`, or into
  the Ansible-owned Kubernetes Secret `services/keycloak-client-secrets` when
  `keycloak_sync_kubernetes=true`.

## Layout

```text
ansible/
├── ansible.cfg
├── .ansible-lint
├── .gitignore
├── collections/
│   └── requirements.yml
├── inventory/
│   ├── development/
│   │   ├── inventory.ini
│   │   └── group_vars/
│   │       └── database_servers.yml
│   └── production/                  # placeholder
│       └── group_vars/
│           └── all.yml
├── playbooks/
│   ├── keycloak.yml
│   └── postgres.yml
├── roles/
│   ├── keycloak/
│   │   ├── defaults/
│   │   │   └── main.yml
│   │   └── tasks/
│   │       ├── main.yml
│   │       ├── admin_tokens.yml
│   │       ├── realms.yml
│   │       ├── roles.yml
│   │       ├── clients.yml
│   │       ├── admin_client_roles.yml
│   │       ├── auth_env.yml
│   │       └── kubernetes_secrets.yml
│   └── postgres/
│       ├── defaults/
│       │   └── main.yml
│       └── tasks/
│           ├── main.yml
│           ├── users.yml
│           ├── databases.yml
│           └── verify.yml
└── vault/
    ├── database.yml                 # encrypted; never commit a plaintext version
    └── keycloak.yml                 # encrypted; never commit a plaintext version
```

| Path | Purpose |
| --- | --- |
| `ansible.cfg` | Defaults for local runs; the default inventory is `inventory/development/inventory.ini`. |
| `inventory/development/inventory.ini` | `database_servers` and `keycloak_servers` groups, both using `ansible_connection=local`. |
| `inventory/development/group_vars/database_servers.yml` | Non-sensitive development connection settings (`postgres_host`, `postgres_port`, `postgres_admin_user`, `postgres_default_db`). |
| `inventory/production/` | Production inventory; currently mirrors `inventory/development`, including `inventory.ini`, `group_vars/all.yml`, and `group_vars/database_servers.yml`. |
| `playbooks/postgres.yml` | Runs the `postgres` role and loads the database Vault file. |
| `playbooks/keycloak.yml` | Runs the `keycloak` role and loads the Keycloak Vault file. |
| `roles/postgres/defaults/main.yml` | Service database definitions (`postgres_databases`); overridable per environment. |
| `roles/keycloak/defaults/main.yml` | Realm, client, audience, realm-role, and Auth Service sync settings. |
| `collections/requirements.yml` | Pins `community.postgresql` 5.1.3 and `middleware_automation.keycloak` 3.0.0. |

## How variables are loaded

1. `ansible.cfg` selects `inventory/development/inventory.ini`.
2. Because `group_vars/` sits next to the inventory file, Ansible loads
   `inventory/development/group_vars/database_servers.yml` automatically.
3. Each role loads `roles/<role>/defaults/main.yml` automatically.
4. Each playbook loads its Vault file explicitly with `vars_files`, so secrets
   stay outside `group_vars/`.

## Keycloak provisioning values

`roles/keycloak/defaults/main.yml` is the source of truth for the provisioned
resources:

| Variable | Value | Purpose |
| --- | --- | --- |
| `keycloak_url` | `http://localhost:8180` | Keycloak endpoint used by Ansible (the published Compose port). |
| `admin_client_id` | `admin-cli` | Master-realm client used only to obtain the provisioning token. Never used by the application. |
| `realm_name` | `inventory-realm` | Application realm. |
| `app_client_id` | `inventory-client` | Regular application client (confidential, Direct Access Grants on). |
| `app_admin_client_id` | `inventory-admin-client` | Admin API client (confidential, service accounts on). |
| `app_audience` | `inventory-app` | Audience mapper attached to `inventory-client`. |
| `keycloak_realm_roles` | `staff`, `manager`, `system_administrator` | Realm roles created by the role. Must match `DefaultRoles.cs`. |
| `keycloak_admin_client_realm_management_roles` | `view-users`, `manage-users`, `view-realm`, `manage-realm` | `realm-management` roles granted to the admin client. |

The `keycloak` role does **not** generate or rotate the client secrets. It reads
the secrets Keycloak already generated:

- `keycloak_app_client_secret` for `inventory-client`;
- `keycloak_admin_client_secret` for `inventory-admin-client`.

Both reads are protected with `no_log: true` and the values are never printed.

### Runtime Auth Service settings

After the clients are created, `roles/keycloak/tasks/auth_env.yml` writes the
client IDs and generated secrets to the untracked `.env` that Docker Compose
interpolates:

```text
KEYCLOAK_REALM
KEYCLOAK_AUDIENCE
KEYCLOAK_CLIENT_ID
KEYCLOAK_ADMIN_CLIENT_ID
KEYCLOAK_CLIENT_SECRET
KEYCLOAK_ADMIN_CLIENT_SECRET
```

The file is not tracked by Git. The secret writes are protected with
`no_log: true`. To skip the sync, run with `-e keycloak_sync_auth_env=false`.
To target a different file, set `keycloak_auth_env_file`.

The role fails instead of creating the file when it is missing. Create it from
`.env.example` first. `.env` is only for Docker Compose; Kubernetes reads the
generated secrets from `services/keycloak-client-secrets` instead of a host
file. For production, prefer External Secrets Operator or another external
secret store rather than writing a host file.

### Kubernetes synchronization

Run `make deploy-keycloak` (recommended), or pass
`-e keycloak_sync_kubernetes=true` together with
`-e keycloak_sync_auth_env=false`, to write the generated secrets to the
dedicated Kubernetes Secret. This role is the only writer; `make prep` does not
touch the Secret and no static manifest defines it.

The task stores two checksum annotations on the Secret. Neither contains a
secret value:

- `inventory/keycloak-client-secrets-checksum` — checksum of the values the role
  most recently wrote;
- `inventory/keycloak-client-secrets-rollout` — checksum whose `auth-service`
  rollout completed successfully.

`auth-service` is restarted only when the rollout annotation does not match the
current checksum. The rollout annotation is written only after
`kubectl rollout status` succeeds, so a failed or interrupted restart is retried
on the next run instead of being skipped as “unchanged”. When the Deployment
does not exist yet, the role records the checksum as processed and skips the
restart; the first pods read the Secret when they start.

| Variable | Default | Purpose |
| --- | --- | --- |
| `keycloak_kubernetes_client_secret_name` | `keycloak-client-secrets` | Secret name in the services namespace. |
| `keycloak_kubernetes_client_secret_namespace` | `services` | Secret namespace. |
| `keycloak_kubernetes_auth_namespace` | `services` | Namespace of the consumer Deployment. |
| `keycloak_kubernetes_auth_deployment` | `auth-service` | Deployment restarted when a checksum has not completed a rollout. |
| `keycloak_kubernetes_restart_consumers` | `true` | Restart the consumer when required. |

The Secret keys are `KEYCLOAK_CLIENT_SECRET` and `KEYCLOAK_ADMIN_CLIENT_SECRET`;
values are piped to `kubectl` via `stdin`, never printed, and protected with
`no_log: true`.

## Prerequisites

Run these from `ansible/`:

```bash
ansible-galaxy collection install -r collections/requirements.yml
sudo dnf install python3-psycopg2
```

`community.postgresql` also supports the psycopg 3 driver. On Fedora, either
`python3-psycopg2` or `python3-psycopg3` works. On other systems, a pip install
such as `python3 -m pip install "psycopg[binary]"` is an alternative.

The driver runs on the Ansible controller (this machine). Do not modify the
PostgreSQL container or image to add it.

Keycloak must already be running and reachable at `keycloak_url`; the role does
not install or start it.

## Vault

`vault/database.yml` is encrypted and holds the PostgreSQL admin password used
to provision roles and databases, plus the per-service role passwords.
`vault/keycloak.yml` is encrypted and holds the Keycloak master-realm admin
password used to obtain the provisioning token.

The roles reference these variables:

- `vault_postgres_admin_password`
- `vault_product_db_password`
- `vault_inventory_db_password`
- `vault_procurement_db_password`
- `vault_notification_db_password`
- `vault_supplier_db_password`
- `vault_keycloak_db_password`
- `vault_keycloak_admin_password`

`vault/database.yml` must contain the PostgreSQL admin password plus the six
service database passwords before the `postgres` playbook runs. The three newer
keys (`vault_procurement_db_password`, `vault_notification_db_password`,
`vault_supplier_db_password`) are required by
`roles/postgres/defaults/main.yml`; `ansible-vault edit vault/database.yml`
without the Vault password is a manual step.

The Auth Service is Keycloak-only and has no local database, so there is no
`vault_auth_db_password`.

Create or edit the files with:

```bash
cd ansible
ansible-vault create vault/database.yml
ansible-vault edit vault/database.yml
ansible-vault create vault/keycloak.yml
ansible-vault edit vault/keycloak.yml
```

Never commit a plaintext copy or a Vault password file. Do not print the
decrypted contents.

## Run the playbooks

From `ansible/`:

```bash
ansible-playbook playbooks/postgres.yml --ask-vault-pass
ansible-playbook playbooks/keycloak.yml --ask-vault-pass
```

If you keep a Vault password file outside the repository, pass it explicitly:

```bash
ansible-playbook playbooks/keycloak.yml \
  --vault-password-file ~/.config/ansible/vault-pass
```

To use a different inventory later:

```bash
ansible-playbook -i inventory/production/inventory.ini \
  playbooks/keycloak.yml --ask-vault-pass
```

`ansible.cfg` is discovered from the current working directory, so run the
command from `ansible/`. From the repository root, use:

```bash
ANSIBLE_CONFIG=ansible/ansible.cfg \
  ansible-playbook ansible/playbooks/keycloak.yml --ask-vault-pass
```

## Validation

```bash
ansible-inventory -i inventory/development/inventory.ini --graph
ansible-playbook playbooks/postgres.yml --syntax-check --ask-vault-pass
ansible-playbook playbooks/keycloak.yml --syntax-check --ask-vault-pass

# Roles and inventory can be linted without the Vault password.
ansible-lint roles inventory

# Linting the playbooks needs the Vault password because ansible-lint runs a
# syntax check that loads the Vault files.
ANSIBLE_VAULT_PASSWORD_FILE=~/.config/ansible/vault-pass ansible-lint
```

Both playbooks are idempotent: a second run against already-provisioned
resources should report no changes and must not rotate the generated client
secrets.
