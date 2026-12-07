# Kubernetes monitoring

This stack collects application HTTP metrics from the seven DEPI backend Services and container metrics from Kubernetes. It provisions the **DEPI GB – Application and Kubernetes** Grafana dashboard and Prometheus alerts for failed scrapes and missing backend targets.

## Install

Use a Kubernetes 1.25+ cluster with Helm and kubectl. Deploy the application from the same Git revision so its Services have the monitoring label and the named `http` port. Rebuild and deploy the Procurement image from this revision to enable its latency histogram. These steps work with a local cluster or the team's AWS cluster.

Run from the repository root:

```bash
helm upgrade --install depi-monitoring \
  oci://ghcr.io/prometheus-community/charts/kube-prometheus-stack \
  --version 94.5.0 \
  --namespace monitoring --create-namespace \
  --values deploy/monitoring/values.yaml --wait --timeout 10m
kubectl apply -k deploy/monitoring
```

Helm installs the Prometheus Operator and its CRDs first. The second command installs the ServiceMonitor, the alert rules, and the Grafana dashboard ConfigMap. The app's Argo CD Application applies the Service definitions under `deploy/k8s`. During branch testing, deploy the app from the monitoring branch or apply its Service definitions on the test cluster so their labels and port names match. Run the monitoring commands again when those files change. Keep the Helm release and namespace names shown above because the discovery labels and Grafana provisioning use them.

## Open the dashboards

Open each port-forward in its own terminal:

```bash
kubectl -n monitoring port-forward svc/depi-monitoring-grafana 3000:80
kubectl -n monitoring port-forward svc/depi-monitoring-kube-prome-prometheus 9090:9090
```

Open Grafana at http://localhost:3000 and use the `admin` account. To retrieve the generated password locally:

```bash
kubectl -n monitoring get secret depi-monitoring-grafana \
  -o jsonpath='{.data.admin-password}' | base64 --decode
```

Open Prometheus at http://localhost:9090. The monitoring UIs are accessed through port-forwarding by default. The demo configuration keeps up to seven days of metrics and uses the chart's default ephemeral storage. The custom alerts appear in Prometheus and Alertmanager. A team notification receiver can be configured separately if needed.

## Demo and verification

1. In **Prometheus → Status → Targets**, find the DEPI backend targets and verify that each running service scrapes successfully at `/metrics`. The PromQL query `count by (service) (up{job="depi-gb-backend"} == 1)` shows the number of healthy targets by service. Expect seven services when the full application is running.
2. In Grafana, open **DEPI GB – Application and Kubernetes**. Send several requests through the application gateway, then allow at least two scrapes for request and latency rates to appear. The dashboard shows scrape health, request rate, HTTP 5xx percentage, p95 latency, CPU usage, and memory working set. Rates include any health and scrape traffic that the service instruments. The 5xx percentage has no value when the request rate is zero.
3. On a disposable test deployment, scale Inventory to zero and leave it stopped for five minutes after the rule enters its pending state. Confirm `DepiBackendServiceDown` fires in **Prometheus → Alerts**, then restore the original replica count. This check relies on the chart's kube-state-metrics integration to retain information about the Service when it has no pod endpoints.
4. If no targets are discovered, check the Service label, the `http` port name, the application namespace, and the release label on the ServiceMonitor. If a target is down, check the running pods, Kubernetes EndpointSlices, and the response from `/metrics`.
