# PROC-004 — Evidence

## Sprint metadata

- Date: 2026-11-27 (evidence captured)
- Reviewed: 2026-12-07
- Branch: `feat/proc-004-draft-orders`
- Commit: `fb3e14f` (implementation); documentation in the follow-up commit
- Database: PostgreSQL 18.7 on `localhost:5432/procurement_db`
- Reviewer: self-review (implementation, tests, and live API checks)

## 1. Create Draft

```bash
curl -i -X POST http://localhost:18084/api/v1/procurement/purchase-orders \
  -H 'Content-Type: application/json' \
  -H 'X-User-Id: 00000000-0000-0000-0000-000000000010' \
  -H 'X-User-Roles: MANAGER' \
  -H 'X-Correlation-Id: proc-004-create' \
  -d '{
    "supplierId": "11111111-1111-1111-1111-111111111111",
    "lines": [
      { "productId": "22222222-2222-2222-2222-222222222222", "quantity": 10.000 },
      { "productId": "33333333-3333-3333-3333-333333333333", "quantity": 5.500 }
    ]
  }'
```

```text
HTTP/1.1 201
X-Correlation-Id: proc-004-create
Location: /api/v1/procurement/purchase-orders/085aece0-4005-465c-ab72-04dff2b46a6b
Content-Type: application/json

{"id":"085aece0-4005-465c-ab72-04dff2b46a6b","supplierId":"11111111-1111-1111-1111-111111111111","status":"DRAFT","createdBy":"00000000-0000-0000-0000-000000000010","createdAt":"2026-11-27T14:19:52.809230717Z","updatedAt":"2026-11-27T14:19:52.809230717Z","version":0,"lines":[{"id":"e59e5ee3-ef20-4636-921e-6df65883e3c2","productId":"22222222-2222-2222-2222-222222222222","orderedQuantity":10.000,"receivedQuantity":0},{"id":"a13089cd-c07a-4b0c-8c7c-98e6c57a2fa0","productId":"33333333-3333-3333-3333-333333333333","orderedQuantity":5.500,"receivedQuantity":0}]}
```

The service generated the order UUID and every line UUID. The order starts in
`DRAFT` with `version` 0 and `receivedQuantity` 0.

## 2. Retrieve and list

```bash
curl -i -H 'X-User-Id: 00000000-0000-0000-0000-000000000010' \
  -H 'X-User-Roles: MANAGER' \
  http://localhost:18084/api/v1/procurement/purchase-orders/085aece0-4005-465c-ab72-04dff2b46a6b

curl -i -H 'X-User-Id: 00000000-0000-0000-0000-000000000010' \
  -H 'X-User-Roles: MANAGER' \
  'http://localhost:18084/api/v1/procurement/purchase-orders?page=0&size=20'
```

```text
HTTP/1.1 200
Content-Type: application/json

{"id":"085aece0-4005-465c-ab72-04dff2b46a6b","supplierId":"11111111-1111-1111-1111-111111111111","status":"DRAFT","createdBy":"00000000-0000-0000-0000-000000000010","createdAt":"2026-11-27T14:19:52.809231Z","updatedAt":"2026-11-27T14:19:52.809231Z","version":0,"lines":[{"id":"e59e5ee3-ef20-4636-921e-6df65883e3c2","productId":"22222222-2222-2222-2222-222222222222","orderedQuantity":10.000,"receivedQuantity":0.000},{"id":"a13089cd-c07a-4b0c-8c7c-98e6c57a2fa0","productId":"33333333-3333-3333-3333-333333333333","orderedQuantity":5.500,"receivedQuantity":0.000}]}
```

```text
HTTP/1.1 200
Content-Type: application/json

{"content":[{"id":"085aece0-4005-465c-ab72-04dff2b46a6b","supplierId":"11111111-1111-1111-1111-111111111111","status":"DRAFT","createdBy":"00000000-0000-0000-0000-000000000010","createdAt":"2026-11-27T14:19:52.809231Z","updatedAt":"2026-11-27T14:19:52.809231Z","version":0,"lines":[{"id":"e59e5ee3-ef20-4636-921e-6df65883e3c2","productId":"22222222-2222-2222-2222-222222222222","orderedQuantity":10.000,"receivedQuantity":0.000},{"id":"a13089cd-c07a-4b0c-8c7c-98e6c57a2fa0","productId":"33333333-3333-3333-3333-333333333333","orderedQuantity":5.500,"receivedQuantity":0.000}]}],"page":0,"size":20,"totalElements":1,"totalPages":1}
```

## 3. Edit rules

The creator replaced the supplier and line quantities. Existing product lines
kept their IDs, so the database unique constraint was never violated:

```text
HTTP/1.1 200
{"id":"085aece0-4005-465c-ab72-04dff2b46a6b","supplierId":"44444444-4444-4444-4444-444444444444","status":"DRAFT","createdBy":"00000000-0000-0000-0000-000000000010","createdAt":"2026-11-27T14:19:52.809231Z","updatedAt":"2026-11-27T14:20:10.270273010Z","version":1,"lines":[{"id":"e59e5ee3-ef20-4636-921e-6df65883e3c2","productId":"22222222-2222-2222-2222-222222222222","orderedQuantity":12.000,"receivedQuantity":0.000},{"id":"a13089cd-c07a-4b0c-8c7c-98e6c57a2fa0","productId":"33333333-3333-3333-3333-333333333333","orderedQuantity":3.000,"receivedQuantity":0.000}]}
```

A Manager who is not the creator can edit any Draft:

```text
HTTP/1.1 200
{"id":"085aece0-4005-465c-ab72-04dff2b46a6b","supplierId":"44444444-4444-4444-4444-444444444444","status":"DRAFT","createdBy":"00000000-0000-0000-0000-000000000010","createdAt":"2026-11-27T14:19:52.809231Z","updatedAt":"2026-11-27T14:20:16.341993163Z","version":2,"lines":[{"id":"e59e5ee3-ef20-4636-921e-6df65883e3c2","productId":"22222222-2222-2222-2222-222222222222","orderedQuantity":11.000,"receivedQuantity":0.000}]}
```

`STAFF` cannot edit a Draft:

```text
HTTP/1.1 403
Content-Type: application/problem+json

{"type":"https://depigb.example/problems/access-denied","title":"Forbidden","status":403,"detail":"Access denied.","instance":"/api/v1/procurement/purchase-orders/085aece0-4005-465c-ab72-04dff2b46a6b","code":"ACCESS_DENIED"}
```

A non-Draft order cannot be edited (status seeded to `SUBMITTED` directly for
this check):

```text
HTTP/1.1 409
Content-Type: application/problem+json

{"type":"https://depigb.example/problems/order-not-editable","title":"Conflict","status":409,"detail":"Only draft orders can be edited.","instance":"/api/v1/procurement/purchase-orders/085aece0-4005-465c-ab72-04dff2b46a6b","code":"ORDER_NOT_EDITABLE"}
```

Two overlapping edits produced a real optimistic lock conflict:

```text
HTTP/1.1 409
Content-Type: application/problem+json

{"type":"https://depigb.example/problems/concurrent-update","title":"Conflict","status":409,"detail":"The order was changed by another request. Reload and try again.","instance":"/api/v1/procurement/purchase-orders/085aece0-4005-465c-ab72-04dff2b46a6b","code":"CONCURRENT_UPDATE"}
```

`STAFF` cannot create:

```text
HTTP/1.1 403
{"type":"https://depigb.example/problems/access-denied","title":"Forbidden","status":403,"detail":"Access denied.","instance":"/api/v1/procurement/purchase-orders","code":"ACCESS_DENIED"}
```

## 4. Validation and error contract

Empty lines:

```text
HTTP/1.1 400
{"type":"https://depigb.example/problems/validation-failed","title":"Bad Request","status":400,"detail":"Request validation failed.","instance":"/api/v1/procurement/purchase-orders","code":"VALIDATION_FAILED","errors":[{"message":"at least one line is required","field":"lines"}]}
```

Missing supplier:

```text
HTTP/1.1 400
{"type":"https://depigb.example/problems/validation-failed","title":"Bad Request","status":400,"detail":"Request validation failed.","instance":"/api/v1/procurement/purchase-orders","code":"VALIDATION_FAILED","errors":[{"message":"supplierId is required","field":"supplierId"}]}
```

Zero quantity:

```text
HTTP/1.1 400
{"type":"https://depigb.example/problems/validation-failed","title":"Bad Request","status":400,"detail":"Request validation failed.","instance":"/api/v1/procurement/purchase-orders","code":"VALIDATION_FAILED","errors":[{"message":"quantity must be greater than zero","field":"lines[0].quantity"}]}
```

Negative quantity:

```text
HTTP/1.1 400
{"type":"https://depigb.example/problems/validation-failed","title":"Bad Request","status":400,"detail":"Request validation failed.","instance":"/api/v1/procurement/purchase-orders","code":"VALIDATION_FAILED","errors":[{"message":"quantity must be greater than zero","field":"lines[0].quantity"}]}
```

Duplicate product:

```text
HTTP/1.1 400
{"type":"https://depigb.example/problems/duplicate-product-line","title":"Bad Request","status":400,"detail":"A product may appear only once in a purchase order.","instance":"/api/v1/procurement/purchase-orders","code":"DUPLICATE_PRODUCT_LINE"}
```

Missing order:

```text
HTTP/1.1 404
{"type":"https://depigb.example/problems/order-not-found","title":"Not Found","status":404,"detail":"Purchase order not found.","instance":"/api/v1/procurement/purchase-orders/00000000-0000-0000-0000-000000000000","code":"ORDER_NOT_FOUND"}
```

Page size above 100:

```text
HTTP/1.1 400
{"type":"https://depigb.example/problems/validation-failed","title":"Bad Request","status":400,"detail":"Request validation failed.","instance":"/api/v1/procurement/purchase-orders","code":"VALIDATION_FAILED","errors":[{"message":"must be less than or equal to 100","field":"list.size"}]}
```

Malformed order ID:

```text
HTTP/1.1 400
{"type":"https://depigb.example/problems/validation-failed","title":"Bad Request","status":400,"detail":"Request parameter has an invalid value.","instance":"/api/v1/procurement/purchase-orders/not-a-uuid","code":"VALIDATION_FAILED"}
```

## 5. Tests

```bash
./gradlew test --tests '*PurchaseOrder*'
```

```text
BUILD SUCCESSFUL in 17s
4 actionable tasks: 2 executed, 2 up-to-date
```

Test result summaries from `build/test-results/test/`:

```text
PurchaseOrderControllerTest: tests=14 failures=0 errors=0 skipped=0
PurchaseOrderRepositoryTest: tests=5 failures=0 errors=0 skipped=0
PurchaseOrderServiceTest: tests=10 failures=0 errors=0 skipped=0
PurchaseOrderTest: tests=13 failures=0 errors=0 skipped=0
```

Full build:

```bash
./gradlew clean build
```

```text
> Task :test
> Task :check
> Task :build

BUILD SUCCESSFUL in 30s
8 actionable tasks: 8 executed
```

The full suite ran 108 tests with 0 failures, 0 errors, and 0 skipped.

## 6. Files changed

Tracked modifications:

```text
 .../docs/plan/decisions.md                         |  12 +-
 .../adapter/in/web/ProblemDetailExceptionHandler.java |  91 ++++++
 .../adapter/out/persistence/PurchaseOrderJpaEntity.java |   2 +
 .../adapter/out/persistence/PurchaseOrderJpaRepository.java |   8 +-
 .../adapter/out/persistence/PurchaseOrderPersistenceAdapter.java |  22 ++-
 .../application/port/out/PurchaseOrderRepositoryPort.java |   9 ++
 .../domain/model/PurchaseOrder.java                | 172 +++++++++++++
 7 files changed, 311 insertions(+), 5 deletions(-)
```

New files:

```text
adapter/in/web/PurchaseOrderController.java
adapter/in/web/PurchaseOrderWebMapper.java
adapter/in/web/dto/CreatePurchaseOrderRequest.java
adapter/in/web/dto/UpdatePurchaseOrderRequest.java
adapter/in/web/dto/PurchaseOrderLineRequest.java
adapter/in/web/dto/PurchaseOrderResponse.java
adapter/in/web/dto/PurchaseOrderLineResponse.java
adapter/in/web/dto/PageResponse.java
application/model/Actor.java
application/model/PageResult.java
application/port/in/CreatePurchaseOrderCommand.java
application/port/in/UpdatePurchaseOrderCommand.java
application/port/in/CreatePurchaseOrderUseCase.java
application/port/in/UpdatePurchaseOrderUseCase.java
application/port/in/GetPurchaseOrderUseCase.java
application/port/in/ListPurchaseOrdersUseCase.java
application/service/PurchaseOrderService.java
domain/model/PurchaseOrderLineDraft.java
domain/exception/AccessDenied.java
domain/exception/DuplicateProductLine.java
domain/exception/InvalidQuantity.java
domain/exception/OrderNotEditable.java
domain/exception/OrderNotFound.java
src/test/java/.../domain/model/PurchaseOrderTest.java
src/test/java/.../application/service/PurchaseOrderServiceTest.java
src/test/java/.../adapter/in/web/PurchaseOrderControllerTest.java
src/test/java/.../adapter/out/persistence/PurchaseOrderRepositoryTest.java
docs/plan/03-proc-004-draft-orders/ (README, tasks, acceptance, evidence, runbook)
```

## 7. Known limitations

- Submit/approve/cancel still belong to PROC-005; a non-Draft order can only be
  produced by seeding the database until then.
- Supplier and product existence are not validated; PROC-006 adds the reference
  checks.
- `SYSTEM_ADMIN` remains denied by the PROC-003 role matrix.
- The gateway header trust model is still a deployment requirement: the service
  must not be reachable without the gateway.
- The curl checks ran against a local PostgreSQL 18.7 instance; the runbook
  container is PostgreSQL 16. The schema and tests are unchanged by that
  difference.

## 8. Review sign-off

- [x] All acceptance criteria verified.
- [x] API examples match the implementation.
- [x] Diff reviewed and accepted.

Review notes:

- The diff is limited to PROC-004; no lifecycle, receiving, reference-validation,
  event, or client code was added.
- The web adapter enforces the role matrix and the service repeats the business
  rules, so a non-HTTP caller cannot bypass Manager-only create or owner-or-Manager
  edit.
- Error responses use `ProblemDetail` with stable `code` values and do not include
  identity, stack traces, or internal identifiers.
- Pagination uses the shared `PageResponse` shape with the accepted D5 default and
  cap, and the list query is ordered by `createdAt DESC, id ASC`.
- Order and line updates were verified against PostgreSQL, including line removal
  and optimistic-lock conflicts.
