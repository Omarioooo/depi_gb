# Sprint 03 — PROC-004: Draft Purchase Orders — Runbook

## Preconditions

- PROC-002 (persistence) and PROC-003 (authorization) are `done`.
- Decisions D2, D3, D4, D5, and D7 are `accepted` in
  [`../decisions.md`](../decisions.md).
- PostgreSQL 16 is available for the full application context tests.
- No RabbitMQ is needed; PROC-004 does not publish events.

## 1. Prepare

```bash
cd backend/services/Procurement
git switch feat/proc-003-authorization
git switch -c feat/proc-004-draft-orders
./gradlew clean test
```

Expected: `BUILD SUCCESSFUL`. PROC-004 builds on the PROC-003 branch until that
sprint is merged.

## 2. Start PostgreSQL

```bash
docker run --rm -d --name procurement-pg \
  -e POSTGRES_DB=procurement_db \
  -e POSTGRES_USER=procurement \
  -e POSTGRES_PASSWORD=procurement \
  -p 5432:5432 postgres:16
```

The local development database may also be used if it exposes the same
credentials:

```bash
PGPASSWORD=procurement psql -h localhost -U procurement -d procurement_db -c 'select 1'
```

## 3. Implement

Work through [`tasks.md`](./tasks.md). Keep the build green after each group:

```bash
./gradlew test
```

The slice has four parts:

1. Domain rules on `PurchaseOrder` (create, replace lines, edit ownership,
   duplicate-product guard) plus typed domain exceptions.
2. Inbound ports and `PurchaseOrderService`, with the gateway identity passed in
   explicitly as an application `Actor`.
3. The REST adapter at `/api/v1/procurement/purchase-orders`, with validated
   request DTOs, `201 + Location` on create, `PageResponse` for lists, and
   `ProblemDetail` mappings.
4. Repository support for paginated, stably ordered reads with lines loaded in
   batches.

## 4. Verify

| Check | Command | Expected |
|---|---|---|
| Build | `./gradlew clean build` | `BUILD SUCCESSFUL` |
| Tests | `./gradlew test` | all green |
| Create | `curl -i -X POST .../purchase-orders` as `MANAGER` | `201`, `Location`, UUID body |
| Read | `curl .../purchase-orders/{id}` | `200` with lines |
| List | `curl '.../purchase-orders?page=0&size=20'` | `200` with page metadata |
| Staff create | same `POST` with `X-User-Roles: STAFF` | `403 ACCESS_DENIED` |
| Validation | `POST` with empty lines / zero quantity | `400 VALIDATION_FAILED` |
| Missing order | `GET .../purchase-orders/{random-uuid}` | `404 ORDER_NOT_FOUND` |

## 5. Capture evidence

Fill [`evidence.md`](./evidence.md) with real commands and output. Do not paste
fabricated or truncated results.

## 6. Clean up

```bash
docker rm -f procurement-pg 2>/dev/null || true
git status
```
