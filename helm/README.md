# Helm authority

Kubernetes deployments in this repository use **`deploy/kubernetes/helm/`**.
The repository-root `helm/keycloak`, `helm/rabbitmq`, and other charts here are
not part of the documented Kubernetes install; in particular, do not substitute
`helm/keycloak` for `deploy/kubernetes/helm/keycloak`.

Keycloak chart authority: `deploy/kubernetes/helm/keycloak` (Bitnami
`keycloak` chart `25.2.0`, release `keycloak`, namespace `infra`).
# Checked-in Kubernetes configuration source: `deploy/kubernetes/`.
