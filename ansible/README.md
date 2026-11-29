# Ansible — PostgreSQL provisioning

This directory contains the Ansible automation for the PostgreSQL server started
by Docker Compose. The `postgres` role:

- creates one login role per application service;
- creates one database per service, owned by that service role;
- verifies that each service role can connect to its own database.

It does not install PostgreSQL, change the container, or configure Keycloak.
The `keycloak` role and playbook are empty placeholders for future work.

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
│   ├── keycloak.yml                 # placeholder
│   └── postgres.yml
├── roles/
│   ├── keycloak/                    # placeholder
│   └── postgres/
│       ├── defaults/
│       │   └── main.yml
│       └── tasks/
│           ├── main.yml
│           ├── users.yml
│           ├── databases.yml
│           └── verify.yml
└── vault/
    └── database.yml                 # encrypted; never commit a plaintext version
```

| Path | Purpose |
| --- | --- |
| `ansible.cfg` | Defaults for local runs; the default inventory is `inventory/development/inventory.ini`. |
| `inventory/development/inventory.ini` | `database_servers` group with `db_server` using `ansible_connection=local`. |
| `inventory/development/group_vars/database_servers.yml` | Non-sensitive development connection settings (`postgres_host`, `postgres_port`, `postgres_admin_user`, `postgres_default_db`). |
| `inventory/production/` | Empty scaffolding for a future production inventory. |
| `playbooks/postgres.yml` | Runs the `postgres` role and loads the Vault file. |
| `roles/postgres/defaults/main.yml` | Service database definitions (`postgres_databases`); overridable per environment. |
| `roles/postgres/tasks/` | Role tasks, imported in order: `users.yml`, `databases.yml`, `verify.yml`. |
| `collections/requirements.yml` | Pins the `community.postgresql` collection to `5.1.3`. |
| `vault/database.yml` | Encrypted per-service role passwords and the PostgreSQL admin password. |

## How variables are loaded

1. `ansible.cfg` selects `inventory/development/inventory.ini`.
2. Because `group_vars/` sits next to the inventory file, Ansible loads
   `inventory/development/group_vars/database_servers.yml` automatically.
3. The `postgres` role loads `roles/postgres/defaults/main.yml` automatically.
4. `playbooks/postgres.yml` loads `../vault/database.yml` explicitly with
   `vars_files`, so the Vault file stays outside `group_vars/`.

`postgres_databases` in the role defaults holds the database name, owner, and
the Vault variable that supplies each role's password. Override it in an
inventory's `group_vars` when an environment uses different names, users, or
Vault variables.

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

## Vault

`vault/database.yml` is encrypted and holds the PostgreSQL admin password used
to provision roles and databases, plus the per-service role passwords. The role
tasks reference these variables:

- `vault_postgres_admin_password` (admin account used by `users.yml` and `databases.yml`)
- `vault_auth_db_password`
- `vault_product_db_password`
- `vault_inventory_db_password`
- `vault_keycloak_db_password`

Create the file once (or edit it later):

```bash
cd ansible
ansible-vault create vault/database.yml
ansible-vault edit vault/database.yml
```

Never commit a plaintext copy or a Vault password file. Do not print the
decrypted contents.

## Run the playbook

From `ansible/`:

```bash
ansible-playbook playbooks/postgres.yml --ask-vault-pass
```

If you keep a Vault password file outside the repository, pass it explicitly:

```bash
ansible-playbook playbooks/postgres.yml \
  --vault-password-file ~/.config/ansible/vault-pass
```

To use a different inventory later:

```bash
ansible-playbook -i inventory/production/inventory.ini \
  playbooks/postgres.yml --ask-vault-pass
```

`ansible.cfg` is discovered from the current working directory, so run the
command from `ansible/`. From the repository root, use:

```bash
ANSIBLE_CONFIG=ansible/ansible.cfg \
  ansible-playbook ansible/playbooks/postgres.yml --ask-vault-pass
```

## Validation

```bash
ansible-inventory -i inventory/development/inventory.ini --graph
ansible-playbook playbooks/postgres.yml --syntax-check --ask-vault-pass

# Roles and inventory can be linted without the Vault password.
ansible-lint roles inventory

# Linting the playbook needs the Vault password because ansible-lint runs a
# syntax check that loads vault/database.yml.
ANSIBLE_VAULT_PASSWORD_FILE=~/.config/ansible/vault-pass ansible-lint
```

The playbook is idempotent: a second run against an already-provisioned
database should report no changes.
