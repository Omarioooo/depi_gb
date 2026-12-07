# PROC-004 — Tasks

## Prepare

- [x] Accept D2, D3, D4, D5, and D7 in [`../decisions.md`](../decisions.md).
- [x] Create branch `feat/proc-004-draft-orders`.
- [x] Confirm the API examples in the sprint README.
- [x] Run the baseline `./gradlew clean test`.

## Domain

- [x] Add `PurchaseOrder.create(supplierId, createdBy, lines)` with validation.
- [x] Add `PurchaseOrder.replaceLines(lines)`.
- [x] Add `PurchaseOrder.assertEditable()` and ownership checks.
- [x] Add `PurchaseOrder.addLine` / duplicate-product guard.
- [x] Add domain exceptions: `OrderNotFound`, `OrderNotEditable`, `AccessDenied`,
      `DuplicateProductLine`, `InvalidQuantity`.
- [x] Keep the domain free of Spring, JPA, and web types.

## Application

- [x] Add inbound ports for create/update/get/list.
- [x] Add `PurchaseOrderService` implementing them.
- [x] Load the gateway `UserContext` from the request and pass it explicitly into
      the use case.
- [x] Enforce Manager-only create and creator-or-Manager edit in the service.
- [x] Map domain exceptions to application-level errors.

## Web adapter

- [x] Add request/response DTOs with Jakarta Validation annotations.
- [x] Add `PurchaseOrderController` and the four endpoints.
- [x] Return `201` with `Location` on create.
- [x] Add a web mapper for order and line responses.
- [x] Add `PageResponse<T>` and use it for list responses.
- [x] Add `ProblemDetail` mapping for validation, not-found, forbidden, and
      conflict errors.
- [x] Reject `size > 100` with `400`.

## Persistence

- [x] Implement the service against `PurchaseOrderRepositoryPort`.
- [x] Save orders and lines atomically.
- [x] Load lines with the order without N+1 queries.
- [x] Update `updatedAt` on edits.

## Tests

- [x] Domain: create requires supplier and at least one line.
- [x] Domain: zero/negative quantity rejected.
- [x] Domain: duplicate product rejected.
- [x] Domain: only Draft is editable.
- [x] Web: Manager creates a Draft → `201` + `Location`.
- [x] Web: Staff create → `403`.
- [x] Web: creator edits own Draft → `200`.
- [x] Web: another user edits someone else's Draft → `403`.
- [x] Web: Manager edits any Draft → `200`.
- [x] Web: invalid bodies → `400` with field details.
- [x] Web: missing order → `404`.
- [x] Web: list is paginated with stable ordering.
- [x] Repository: order with lines round-trips.

## Documentation

- [x] Document the endpoints and request/response examples in the README.
- [x] Record evidence in [`evidence.md`](./evidence.md).

## Review

- [x] `./gradlew clean build` passes.
- [x] No lifecycle, receiving, or client code was added.
- [x] Diff reviewed and accepted.
