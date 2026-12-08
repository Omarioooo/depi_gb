# Legacy raw infrastructure manifests

**These files are never applied by `make` or by Argo CD.**

They are the raw Keycloak and RabbitMQ manifests from an earlier revision where
those components ran from the upstream images instead of their Helm charts.
They remain in the repository only as reference material.

Why they must stay out of every sync root:

- The Helm releases `keycloak` and `rabbitmq` own the workloads and Services.
  Applying these manifests on top of the charts creates duplicate pods and
  rewrites the Helm Service selectors, which leaves the Services with no ready
  endpoints.
- The `postgres-provision` workflow referenced by the old manifests was removed;
  databases and roles are provisioned only by `ansible/playbooks/postgres.yml`.

If you need to inspect them, do it here. Do not copy them back under
`deploy/kubernetes/k8s/` and do not add this directory to an Argo CD source.
