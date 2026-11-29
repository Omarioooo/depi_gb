# depi_gb

## Ansible Infrastructure Automation

The `ansible/` directory will hold the project's infrastructure automation.
It is currently an empty project scaffold; playbooks, roles, variables, and
inventory values will be added later.

```text
ansible/
├── inventory/
│   ├── development/
│   │   └── hosts.yml
│   └── production/
│       └── hosts.yml
├── playbooks/
│   ├── site.yml
│   ├── postgres.yml
│   └── keycloak.yml
├── roles/
│   ├── postgres/
│   │   ├── tasks/
│   │   ├── handlers/
│   │   ├── defaults/
│   │   ├── vars/
│   │   ├── templates/
│   │   └── files/
│   └── keycloak/
│       ├── tasks/
│       ├── handlers/
│       ├── defaults/
│       ├── vars/
│       ├── templates/
│       └── files/
├── group_vars/
│   ├── all.yml
│   └── production.yml
├── host_vars/
├── collections/
│   └── requirements.yml
├── ansible.cfg
└── README.md
```

- `inventory/` — environment-specific host inventories (`development`, `production`).
- `playbooks/` — top-level playbooks (`site.yml`, `postgres.yml`, `keycloak.yml`).
- `roles/` — reusable roles (`postgres`, `keycloak`), each with the standard
  `tasks`, `handlers`, `defaults`, `vars`, `templates`, and `files` directories.
- `group_vars/` — variables shared by inventory groups (`all`, `production`).
- `host_vars/` — per-host variable overrides (currently empty).
- `collections/` — collection requirements (`requirements.yml`).

This is currently an empty project scaffold. No Ansible code, tasks, inventory
values, variables, or templates are implemented yet; the automation will be
added later.
