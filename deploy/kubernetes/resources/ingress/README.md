# Ingress resources

Every Ingress is a checked-in raw manifest. Each one has a single owner and a
single Makefile target. **No Ingress is part of the Argo CD `Application`.**

| Directory | Ingress | Namespace | Backend Service:port | Applied by |
| --- | --- | --- | --- | --- |
| `services/` | `gateway` | `services` | `gateway:8080` | `make deploy-ingress` |
| `keycloak/` | `keycloak` | `infra` | `keycloak:80` | `make deploy-keycloak` |
| `rabbitmq/` | `rabbitmq` | `infra` | `rabbitmq:15672` | `make deploy-rabbitmq` |
| `jenkins/` | `jenkins` | `infra` | `jenkins:8080` | `make deploy-jenkins` |
| `argocd/` | `argocd` | `argocd` | `argocd-server:80` | `make deploy-argocd` |

Hostnames come from `deploy/kubernetes/resources/environments/local.yaml` and
match `ansible/inventory/development/group_vars/all.yml`:

- `app.local` — gateway and dashboard
- `keycloak.local` — Keycloak
- `rabbitmq.local` — RabbitMQ management UI
- `jenkins.local` — Jenkins
- `argocd.local` — Argo CD

Rules:

- `ingressClassName` is always `traefik`. Traefik and its IngressClass must be
  ready first; each owning target checks this and fails with an actionable
  message instead of applying an Ingress that nothing will serve.
- Backend Service names and ports must match the rendered Services. The
  verification targets compare the live Service port to the Ingress backend port.
- PostgreSQL (5432) and RabbitMQ AMQP (5672) are never exposed through Ingress.
- No TLS Secret or certificate resolver is configured. These routes are plain
  HTTP on the local cluster; add a `tls` block and a resolver before exposing
  them outside the cluster.
