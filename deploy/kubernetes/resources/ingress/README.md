# Ingress resources

Application and infrastructure Ingresses are checked-in raw manifests. Each one
has a single owner and a single Makefile target. The monitoring UIs are the
exception: their Ingresses are rendered by the `monitoring` Helm release from
`helm/monitoring/values-k8s.yaml`, so they stay in the same release as
Prometheus, Grafana, and Alertmanager.

The application gateway Ingress (`services/`) is applied by
`make deploy-ingress`, which `make deploy-platform` runs. When Argo CD is
installed, its `Application` tracks the same `resources/ingress/services`
directory, so Argo CD and the Makefile converge the same file.

The infrastructure Ingresses (`keycloak/`, `rabbitmq/`, `jenkins/`, `argocd/`)
are Makefile-owned and deliberately excluded from the Argo CD `Application`.

| Directory | Ingress | Namespace | Backend Service:port | Applied by |
| --- | --- | --- | --- | --- |
| `services/` | `gateway` | `services` | `gateway:8080` | `make deploy-ingress` (Argo CD tracks the same file when installed) |
| `keycloak/` | `keycloak` | `infra` | `keycloak:80` | `make deploy-keycloak` |
| `rabbitmq/` | `rabbitmq` | `infra` | `rabbitmq:15672` | `make deploy-rabbitmq` |
| `jenkins/` | `jenkins` | `infra` | `jenkins:8080` | `make deploy-jenkins` |
| `argocd/` | `argocd` | `argocd` | `argocd-server:80` | `make deploy-argocd` |
| `helm/monitoring` (values) | `monitoring-grafana` | `monitoring` | `monitoring-grafana:80` | `make deploy-monitoring` |
| `helm/monitoring` (values) | `monitoring-kube-prometheus-prometheus` | `monitoring` | `monitoring-kube-prometheus-prometheus:9090` | `make deploy-monitoring` |
| `helm/monitoring` (values) | `monitoring-kube-prometheus-alertmanager` | `monitoring` | `monitoring-kube-prometheus-alertmanager:9093` | `make deploy-monitoring` |

Hostnames come from `deploy/kubernetes/resources/environments/local.yaml` and
match `ansible/inventory/development/group_vars/all.yml`:

- `app.local` — gateway and dashboard
- `keycloak.local` — Keycloak
- `rabbitmq.local` — RabbitMQ management UI
- `jenkins.local` — Jenkins
- `argocd.local` — Argo CD
- `grafana.local` — Grafana
- `prometheus.local` — Prometheus
- `alertmanager.local` — Alertmanager

The monitoring hostnames are owned by the monitoring Helm values, not by the
Ansible inventory.

Rules:

- `ingressClassName` is always `traefik`. Traefik and its IngressClass must be
  ready first; each owning target checks this and fails with an actionable
  message instead of applying an Ingress that nothing will serve.
- Backend Service names and ports must match the rendered Services. The
  verification targets compare the live Service port to the Ingress backend port.
- PostgreSQL (5432) and RabbitMQ AMQP (5672) are never exposed through Ingress.
- Grafana keeps its built-in login. Prometheus and Alertmanager are protected by
  the `monitoring-basic-auth` Secret and Traefik Middleware, both in the
  `monitoring` namespace. Traefik runs with `allowCrossNamespace: false`, so the
  Ingresses reference the Middleware in their own namespace.
- No TLS Secret or certificate resolver is configured. These routes are plain
  HTTP on the local cluster; add a `tls` block and a resolver before exposing
  them outside the cluster.
