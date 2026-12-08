#!/usr/bin/env bash
set -euo pipefail

# Prints only Secret names and key names. Secret payloads are compared in memory
# and are never printed. Live-cluster checks are read-only.
exec python3 - "$@" <<'PY'
import base64
import json
import os
import subprocess
import sys

mode = sys.argv[1] if len(sys.argv) > 1 else "full"
if mode not in {"infra", "full"}:
    print("usage: check-kubernetes-secrets.sh [infra|full]", file=sys.stderr)
    sys.exit(2)

kubectl = os.environ.get("KUBECTL", "kubectl")
failures = 0


def fail(message: str) -> None:
    global failures
    failures += 1
    print(f"FAIL: {message}", file=sys.stderr)


def load_secret(namespace: str, name: str):
    result = subprocess.run(
        [kubectl, "--namespace", namespace, "get", "secret", name, "-o", "json"],
        check=False,
        capture_output=True,
        text=True,
    )
    if result.returncode != 0:
        fail(f"secret not found or unreadable: {namespace}/{name}")
        return None
    try:
        return json.loads(result.stdout)
    except json.JSONDecodeError:
        fail(f"invalid response for secret: {namespace}/{name}")
        return None


def value(secret, key: str):
    if secret is None:
        return None
    encoded = (secret.get("data") or {}).get(key)
    if encoded is None:
        return None
    try:
        return base64.b64decode(encoded, validate=True).decode("utf-8")
    except (ValueError, UnicodeDecodeError):
        return None


def check_key(secret, namespace: str, name: str, key: str) -> None:
    label = f"{namespace}/{name}.{key}"
    raw = (secret.get("data") or {}).get(key) if secret else None
    if raw is None:
        fail(f"missing key: {label}")
        return
    try:
        decoded = base64.b64decode(raw, validate=True).decode("utf-8")
    except (ValueError, UnicodeDecodeError):
        fail(f"invalid value encoding or content: {label}")
        return
    if not decoded.strip():
        fail(f"empty key: {label}")
    elif decoded.strip() in {"CHANGE_ME", "change_me", "changeme"}:
        fail(f"placeholder key: {label}")


def check_match(left, left_key: str, right, right_key: str) -> None:
    if left is None or right is None:
        return
    left_value = value(left, left_key)
    right_value = value(right, right_key)
    if left_value is None or right_value is None:
        return
    if left_value != right_value:
        fail(f"mismatch keys: {left_key} {right_key}")


def check_configmap_value(namespace: str, name: str, key: str, expected: str) -> None:
    result = subprocess.run(
        [kubectl, "--namespace", namespace, "get", "configmap", name, "-o", "json"],
        check=False,
        capture_output=True,
        text=True,
    )
    if result.returncode != 0:
        fail(f"configmap not found or unreadable: {namespace}/{name}")
        return
    try:
        document = json.loads(result.stdout)
    except json.JSONDecodeError:
        fail(f"invalid response for configmap: {namespace}/{name}")
        return
    actual = (document.get("data") or {}).get(key)
    if actual is None:
        fail(f"missing key: {namespace}/{name}.{key}")
    elif actual != expected:
        fail(f"mismatch key: {namespace}/{name}.{key}")

postgresql = load_secret("infra", "postgresql-secret")
rabbitmq = load_secret("infra", "rabbitmq-secret")
keycloak = load_secret("infra", "keycloak-secret")
services = load_secret("services", "services-secrets")

postgresql_keys = [
    "postgres-password",
    "product-db-password",
    "inventory-db-password",
    "procurement-db-password",
    "notification-db-password",
    "supplier-db-password",
    "keycloak-db-password",
]
service_db_prefixes = {
    "PRODUCT_DB_PASSWORD": "product-db-password",
    "INVENTORY_DB_PASSWORD": "inventory-db-password",
    "PROCUREMENT_DB_PASSWORD": "procurement-db-password",
    "NOTIFICATION_DB_PASSWORD": "notification-db-password",
    "SUPPLIER_DB_PASSWORD": "supplier-db-password",
}

for key in postgresql_keys:
    check_key(postgresql, "infra", "postgresql-secret", key)

check_key(rabbitmq, "infra", "rabbitmq-secret", "password")
check_key(rabbitmq, "infra", "rabbitmq-secret", "erlang-cookie")
check_key(keycloak, "infra", "keycloak-secret", "admin-password")
check_key(keycloak, "infra", "keycloak-secret", "database-password")

for key in service_db_prefixes:
    check_key(services, "services", "services-secrets", key)
for key in ["RABBITMQ_USER", "RABBITMQ_PASSWORD"]:
    check_key(services, "services", "services-secrets", key)

if value(services, "RABBITMQ_USER") not in (None, "admin"):
    fail("mismatch key: services/services-secrets.RABBITMQ_USER")

check_match(keycloak, "database-password", postgresql, "keycloak-db-password")
check_match(rabbitmq, "password", services, "RABBITMQ_PASSWORD")
for service_key, postgresql_key in service_db_prefixes.items():
    check_match(postgresql, postgresql_key, services, service_key)

if mode == "full":
    check_key(services, "services", "services-secrets", "KEYCLOAK_CLIENT_SECRET")
    check_key(services, "services", "services-secrets", "KEYCLOAK_ADMIN_CLIENT_SECRET")
    check_configmap_value("services", "services-configmap", "KEYCLOAK_REALM", "inventory-realm")
    check_configmap_value("services", "services-configmap", "KEYCLOAK_AUDIENCE", "inventory-app")
    check_configmap_value("services", "services-configmap", "KEYCLOAK_CLIENT_ID", "inventory-client")
    check_configmap_value(
        "services", "services-configmap", "KEYCLOAK_ADMIN_CLIENT_ID", "inventory-admin-client"
    )
    check_configmap_value(
        "services",
        "services-configmap",
        "KEYCLOAK_BASE_URL",
        "http://keycloak.infra.svc.cluster.local",
    )

if failures:
    print(f"Secret checks failed: {failures}; no secret values shown.", file=sys.stderr)
    sys.exit(1)

print("Secret key, contract, and matching checks passed; no secret values shown.")
PY
