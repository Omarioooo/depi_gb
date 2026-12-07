# PROC-004 — Acceptance Criteria

Source: [`docs/scope/scope.md`](../../../../../../docs/scope/scope.md), PROC-004.

| ID | Criterion | How to verify | Status |
|---|---|---|---|
| AC-004-1 | Managers can create an order with a supplier ID and one or more product lines. | `POST` as `MANAGER`; expect `201`. | [x] |
| AC-004-2 | The service generates a UUID order ID. | Inspect the response `id`; assert UUID format and persistence. | [x] |
| AC-004-3 | Only Draft orders can be edited. | Seed a non-Draft order; `PUT` returns `409`. | [x] |
| AC-004-4 | The creator can edit their own Draft and Managers can edit any Draft. | Test owner success, other user `403`, Manager success. | [x] |
| AC-004-5 | Empty lines, missing IDs, zero quantities, and negative quantities are rejected. | Parameterized `400` tests. | [x] |
| AC-004-6 | Orders and lines can be retrieved by ID. | `GET` returns the order with all lines. | [x] |
| AC-004-7 | List responses are paginated and support stable ordering. | Request pages; assert ordering and metadata. | [x] |

## Additional checks from the plan

- [x] Staff cannot create orders.
- [x] Duplicate product lines are rejected.
- [x] `size > 100` is rejected.
- [x] Missing order returns `404`.
- [x] Optimistic lock conflict returns `409`.
- [x] Error bodies use `ProblemDetail` and leak nothing internal.

## Evidence required

1. Create/read/edit/list request and response examples.
2. Controller and domain test output.
3. Validation test output.
4. Build output.
