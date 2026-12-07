# Legacy raw infrastructure manifests

These files are kept for reference only. They are **not** part of the Argo CD
source paths and must not be applied.

PostgreSQL, RabbitMQ, and Keycloak are deployed by the Helm releases in
`deploy/kubernetes/helm/`. The raw copies previously created a second owner for
the same components and diverged from the Helm values (service name `postgres`
vs `postgresql`, `postgres` superuser for application traffic, a missing
`postgres-init` ConfigMap, and no per-service roles).

The raw PostgreSQL StatefulSet also referenced a `postgres-init` ConfigMap that
does not exist in the repository. Application databases and roles are now
created by `deploy/kubernetes/k8s/infra/postgres-provision/`.
