# Procurement Service

Java 21 / Spring Boot service for supplier purchase orders and goods receiving.
This service owns `procurement_db`; other services are reached through documented
APIs or RabbitMQ events.

## Delivery plan

The sprint-by-sprint plan for the remaining slices lives in
[`docs/plan/`](docs/plan/README.md). Each sprint directory contains a brief, task
checklist, acceptance criteria, and an evidence template.

## Requirements

- Java 21
- Docker (for the service image and local PostgreSQL 16)

The Gradle wrapper is committed, so a separate Gradle installation is not needed.

## Build and test

```bash
cd backend/services/Procurement
./gradlew clean build
```

## Run locally

```bash
docker run --rm -d --name procurement-pg \
  -e POSTGRES_DB=procurement_db \
  -e POSTGRES_USER=procurement \
  -e POSTGRES_PASSWORD=procurement \
  -p 5432:5432 postgres:16

PROCUREMENT_DB_URL=jdbc:postgresql://localhost:5432/procurement_db \
PROCUREMENT_DB_USERNAME=procurement \
PROCUREMENT_DB_PASSWORD=procurement \
SERVER_PORT=8080 \
APP_ENVIRONMENT=local \
APP_VERSION=1.0-SNAPSHOT \
./gradlew bootRun
```

Runtime configuration comes from environment variables:

| Variable | Default | Purpose |
|---|---|---|
| `SERVER_PORT` | `8080` | HTTP port |
| `APP_ENVIRONMENT` | `local` | Environment name reported by `/api/procurement/status` |
| `APP_VERSION` | `1.0-SNAPSHOT` | Version reported by `/api/procurement/status` |
| `PROCUREMENT_DB_URL` | `jdbc:postgresql://localhost:5432/procurement_db` | PostgreSQL JDBC URL |
| `PROCUREMENT_DB_USERNAME` | `procurement` | PostgreSQL user |
| `PROCUREMENT_DB_PASSWORD` | `procurement` | PostgreSQL password; local default only |

### Database migrations

This service exclusively owns `procurement_db`. Flyway applies forward-only
migrations from `src/main/resources/db/migration` during startup. To verify the
current migration against the runbook database:

```bash
./gradlew bootRun
docker exec procurement-pg psql -U procurement -d procurement_db -c '\d+ purchase_orders'
```

Never edit a migration after it has been applied; add a new migration instead.

### Health and status

```bash
curl http://localhost:8080/actuator/health
curl http://localhost:8080/actuator/health/liveness
curl http://localhost:8080/actuator/health/readiness
curl http://localhost:8080/api/procurement/status
```

## Gateway authorization

Procurement does not authenticate users. The API gateway authenticates the
caller and forwards three trusted headers:

| Header | Required | Meaning |
|---|---|---|
| `X-User-Id` | yes | Stable user identifier (UUID or subject) |
| `X-User-Roles` | yes | Comma-separated roles: `MANAGER`, `STAFF`, `SYSTEM_ADMIN` |
| `X-Correlation-Id` | no | Correlation identifier; generated when absent and always echoed |

Only these endpoints are reachable without identity headers:

- `/actuator/health/**`
- `/actuator/info`
- `/api/procurement/status`

Every other path is protected. The service rejects a missing or blank
`X-User-Id`, a missing role list, duplicate identity headers, and unknown roles
that leave no recognized role. Roles are trimmed, compared case-insensitively,
and unknown names are ignored. `SYSTEM_ADMIN` is recognized but has no
procurement business access by default.

| Operation | MANAGER | STAFF | SYSTEM_ADMIN |
|---|---|---|---|
| Create / edit draft | yes | no | no |
| Read orders and receipts | yes | yes | no |
| Submit order | yes | yes | no |
| Approve / cancel order | yes | no | no |
| Record / retry receipt | yes | yes | no |

Authorization failures return `403` with an RFC 7807 `ProblemDetail`:

```json
{
  "type": "https://depigb.example/problems/access-denied",
  "title": "Forbidden",
  "status": 403,
  "detail": "Access denied.",
  "instance": "/api/v1/procurement/purchase-orders",
  "code": "ACCESS_DENIED"
}
```

The response never contains the user ID, role list, stack trace, or internal
class names. Controllers and use cases call
`AuthorizationRules.require(UserContext, Operation)` before performing work;
later sprints add the business endpoints that use it.

> Header trust is a deployment property. The service must only be reachable
> through the gateway or from the internal network.

## Purchase orders (PROC-004)

All business endpoints require the gateway headers described above. The base
path is `/api/v1/procurement/purchase-orders`.

### Create a Draft

`POST /api/v1/procurement/purchase-orders` (`MANAGER` only)

```json
{
  "supplierId": "11111111-1111-1111-1111-111111111111",
  "lines": [
    { "productId": "22222222-2222-2222-2222-222222222222", "quantity": 10.000 },
    { "productId": "33333333-3333-3333-3333-333333333333", "quantity": 5.500 }
  ]
}
```

Returns `201 Created` with a `Location` header and the order body:

```json
{
  "id": "085aece0-4005-465c-ab72-04dff2b46a6b",
  "supplierId": "11111111-1111-1111-1111-111111111111",
  "status": "DRAFT",
  "createdBy": "00000000-0000-0000-0000-000000000010",
  "createdAt": "2026-11-27T14:19:52.809231Z",
  "updatedAt": "2026-11-27T14:19:52.809231Z",
  "version": 0,
  "lines": [
    {
      "id": "e59e5ee3-ef20-4636-921e-6df65883e3c2",
      "productId": "22222222-2222-2222-2222-222222222222",
      "orderedQuantity": 10.000,
      "receivedQuantity": 0.000
    }
  ]
}
```

### Retrieve and list

```bash
GET /api/v1/procurement/purchase-orders/{orderId}
GET /api/v1/procurement/purchase-orders?page=0&size=20
```

List responses use the shared envelope, ordered by `createdAt DESC, id ASC`.
`size` defaults to 20 and may not exceed 100.

```json
{
  "content": [],
  "page": 0,
  "size": 20,
  "totalElements": 0,
  "totalPages": 0
}
```

### Edit a Draft

`PUT /api/v1/procurement/purchase-orders/{orderId}` replaces the supplier and
the full line set. The caller must be the creator or a `MANAGER`, and the order
must still be `DRAFT`. Lines for products that remain keep their IDs and
received quantities.

```json
{
  "supplierId": "44444444-4444-4444-4444-444444444444",
  "lines": [
    { "productId": "22222222-2222-2222-2222-222222222222", "quantity": 12.000 }
  ]
}
```

### Error codes

| Situation | Status | `code` |
|---|---|---|
| Invalid body, quantity, or empty line set | `400` | `VALIDATION_FAILED` |
| Duplicate product in one order | `400` | `DUPLICATE_PRODUCT_LINE` |
| Order not found | `404` | `ORDER_NOT_FOUND` |
| Caller is not the creator and not a Manager | `403` | `ACCESS_DENIED` |
| Order is not a Draft | `409` | `ORDER_NOT_EDITABLE` |
| Optimistic lock conflict | `409` | `CONCURRENT_UPDATE` |

## Docker

```bash
docker build -t procurement-service:local .
docker run --rm -p 8080:8080 procurement-service:local
```

The runtime image runs as a non-root user.

## Package layout (hexagonal)

```text
com.depigb.procurement
├── domain/                  Pure business model, rules, and exceptions
├── application/
│   ├── port/in/             Use case contracts exposed to inbound adapters
│   ├── port/out/            Persistence, external service, and event contracts
│   └── service/             Use case implementations
├── adapter/
│   ├── in/web/              REST controllers and HTTP DTOs
│   └── out/
│       ├── persistence/     JPA entities, repositories, mappers
│       ├── client/          Supplier, Product, Inventory HTTP clients
│       └── messaging/       Procurement event publisher
└── config/                  Spring wiring between ports and adapters
```

Dependency direction: `adapter` → `application` → `domain`. The domain layer
does not depend on Spring or infrastructure.

> `RabbitAutoConfiguration` remains excluded until PROC-009.
