# Traefik Ingress resources

These Ingresses are the only external routes. Every backend Service is
cluster-internal, and there is no Ingress for PostgreSQL or RabbitMQ AMQP.

| File | Host (placeholder) | Backend | Notes |
| --- | --- | --- | --- |
| `argocd-ingress.yaml` | `argocd.local` | `argocd/argocd-server:80` | Argo CD runs with `server.insecure=true`; Traefik terminates TLS. |
| `jenkins-ingress.yaml` | `jenkins.example.com` | `infra/jenkins:8080` | Jenkins controller Service. |
| `keycloak-ingress.yaml` | `auth.example.com` | `infra/keycloak:80` | Keycloak Service port 80; the container listens on 8080. |
| `rabbitmq-ingress.yaml` | `rabbitmq.example.com` | `infra/rabbitmq:15672` | Management UI only. AMQP 5672 is never exposed. |
| `../../k8s/gateway/ingress.yaml` | no host | `services/gateway:8080` | Existing catch-all route for the dashboard and `/api`. Host-specific routes above take precedence. |

## TLS prerequisites (not configured in Git)

`deploy/kubernetes/helm/traefik/values-k8s.yaml` redirects HTTP to HTTPS on
`websecure`, but no certificate resolver or TLS Secret is committed. Until one
is provided, external requests will be redirected to HTTPS and fail.

Choose one strategy before exposing the cluster:

1. **cert-manager + Traefik ACME** — install cert-manager, add a Traefik
   `certificatesResolvers` entry, and add `tls` blocks that name the resolver.
2. **Pre-created TLS Secret** — create a `kubernetes.io/tls` Secret per host
   (or a wildcard) and reference it from each Ingress `tls` block.

Do not invent a domain, certificate, or Secret name in this repository. Replace
the placeholder hosts consistently in:

- these Ingress files,
- `deploy/kubernetes/resources/configmaps/services-configmap.yaml`
  (`KEYCLOAK_ISSUER`),
- `deploy/kubernetes/helm/keycloak/values-k8s.yaml` (`KC_HOSTNAME`),
- `deploy/kubernetes/helm/argocd/values.yaml` (`global.domain`).
