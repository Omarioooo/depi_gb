"""Parse checked-in Kubernetes YAML without reading Secret payloads."""

from pathlib import Path
import sys

import yaml

k8s_dir = Path(sys.argv[1] if len(sys.argv) > 1 else "deploy/kubernetes")
argocd_app = Path(sys.argv[2] if len(sys.argv) > 2 else "deploy/argocd/application.yaml")

roots = [
    k8s_dir / "k8s",
    k8s_dir / "resources/namespaces",
    k8s_dir / "resources/configs",
    k8s_dir / "resources/ingress",
    argocd_app,
]

for root in roots:
    if root.is_file():
        files = [root]
    else:
        files = sorted(root.rglob("*.yaml")) + sorted(root.rglob("*.yml"))
    for path in files:
        with path.open() as stream:
            list(yaml.safe_load_all(stream))
