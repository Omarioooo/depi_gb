# DEPI Kubernetes monitoring

The `depi-monitoring` Helm release installs Prometheus, Grafana, Alertmanager, node-exporter, and kube-state-metrics. It also installs the ServiceMonitor for the seven backend Services, the DEPI overview dashboard, and Prometheus alert rules. The release runs in `monitoring`. Application workloads and their `/metrics` endpoints are in `services`.

## Install or upgrade

From the repository root, on the Kubernetes context used for the DEPI application:

```bash
kubectl apply -f deploy/kubernetes/resources/namespaces
helm dependency build deploy/kubernetes/helm/monitoring
helm upgrade --install depi-monitoring deploy/kubernetes/helm/monitoring \
  --namespace monitoring \
  --values deploy/kubernetes/helm/monitoring/values-k8s.yaml \
  --wait --timeout 10m
```

The dependency is pinned in `Chart.lock` and pulled from the upstream OCI registry. The chart applies its monitoring resources in the same Helm release as the Prometheus Operator. Argo CD continues to sync the application Services. During branch testing, use the Service manifests from the same revision as this chart. Rebuild the Procurement image from this revision to expose p95 latency buckets.

The UIs use internal Services. Grafana uses a generated admin password by default. For a shared environment, provision a Secret in `monitoring` with `admin-user` and `admin-password` keys and set `kube-prometheus-stack.grafana.admin.existingSecret` in the environment's override file. Keep Secret values outside Git. Prometheus retains up to seven days with ephemeral storage by default. Set `kube-prometheus-stack.prometheus.prometheusSpec.storageSpec` to use a PVC when metrics must survive Pod replacement.

## Verify the deployment

Run the port forwards in separate terminals:

```bash
kubectl -n monitoring port-forward svc/depi-monitoring-grafana 3000:80
kubectl -n monitoring port-forward svc/depi-monitoring-kube-prome-prometheus 9090:9090
```

1. Open Prometheus at http://localhost:9090. In **Status → Targets**, check the targets with job `depi-gb-backend`. Run `count by (service) (up{job="depi-gb-backend"} == 1)` and expect the seven services when the application is running. Kubernetes and node dashboards are also provisioned by the upstream chart.
2. Open Grafana at http://localhost:3000 as `admin`. The default password is available through the `depi-monitoring-grafana` Secret. Run the command below in a private terminal. Open **DEPI GB – Application and Kubernetes** and make several requests through the app. After at least two scrapes, check the request rate, 5xx percentage, p95 latency, and the CPU and memory panels. The request panels include any instrumented health and scrape traffic. A 5xx percentage appears when a service has traffic.
3. On a disposable test cluster, stop Inventory for at least five minutes after its rule becomes pending. If Argo CD self-heal is enabled, pause it for this check so the workload stays stopped, then restore the workload and sync settings. Confirm that `DepiBackendServiceDown` fires and subsequently resolves. `DepiBackendDiscoveryMissing` checks whether all backend targets disappeared. Custom alerts are visible in Prometheus and Alertmanager. Delivery to external receivers requires the team's receiver configuration.

```bash
kubectl -n monitoring get secret depi-monitoring-grafana \
  -o jsonpath='{.data.admin-password}' | base64 --decode
```

If a service is missing, check its `app.kubernetes.io/part-of: depi-gb` label, the named `http` Service port, and the Pod endpoints. If the ServiceMonitor or PrometheusRule is missing from discovery, check that its `release` label matches the Helm release. Rebuild images after changing how a service exposes its metrics.
