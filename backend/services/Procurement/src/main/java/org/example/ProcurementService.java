package org.example;

import jakarta.persistence.criteria.Predicate;
import java.time.LocalDate;
import java.time.ZoneOffset;
import java.util.*;
import java.util.stream.Collectors;
import org.springframework.data.domain.Page;
import org.springframework.data.domain.PageRequest;
import org.springframework.data.domain.Sort;
import org.springframework.data.jpa.domain.Specification;
import org.springframework.http.HttpStatus;
import org.springframework.stereotype.Service;
import org.springframework.transaction.support.TransactionTemplate;

@Service
public class ProcurementService {
    private final PurchaseOrderRepository orders;
    private final GoodsReceiptRepository receipts;
    private final InventoryClient inventory;
    private final TransactionTemplate tx;

    public ProcurementService(PurchaseOrderRepository orders, GoodsReceiptRepository receipts, InventoryClient inventory, TransactionTemplate tx) {
        this.orders = orders;
        this.receipts = receipts;
        this.inventory = inventory;
        this.tx = tx;
    }

    // shortcut: the supplier ID is not checked against the Supplier service; add a SupplierClient call if bad IDs show up.
    public PurchaseOrder create(UUID supplierId, String notes, List<PurchaseOrder.LineRequest> lines, String actor) {
        return orders.save(new PurchaseOrder(supplierId, notes, lines, actor));
    }

    /** FR-PROC-13: filters by supplier, status and creation date range (whole days, UTC, both inclusive). */
    public Page<PurchaseOrder> search(UUID supplierId, PurchaseOrder.Status status, LocalDate from, LocalDate to, int page, int pageSize) {
        Specification<PurchaseOrder> spec = (root, query, cb) -> {
            var where = new ArrayList<Predicate>();
            if (supplierId != null) where.add(cb.equal(root.get("supplierId"), supplierId));
            if (status != null) where.add(cb.equal(root.get("status"), status));
            if (from != null) where.add(cb.greaterThanOrEqualTo(root.get("createdAt"), from.atStartOfDay(ZoneOffset.UTC).toInstant()));
            if (to != null) where.add(cb.lessThan(root.get("createdAt"), to.plusDays(1).atStartOfDay(ZoneOffset.UTC).toInstant()));
            return cb.and(where.toArray(Predicate[]::new));
        };
        return orders.findAll(spec, PageRequest.of(page - 1, pageSize, Sort.by(Sort.Direction.DESC, "createdAt").and(Sort.by("id"))));
    }

    public PurchaseOrder get(UUID id) {
        return orders.findById(id).orElseThrow(ApiException::notFound);
    }

    public List<GoodsReceipt> receiptsOf(UUID orderId) {
        return receipts.findByOrderIdOrderByReceivedAtDesc(orderId);
    }

    public PurchaseOrder submit(UUID id) {
        return change(id, PurchaseOrder::submit);
    }

    public PurchaseOrder approve(UUID id, String actor) {
        return change(id, order -> order.approve(actor));
    }

    public PurchaseOrder cancel(UUID id) {
        return change(id, order -> {
            if (!receipts.findByOrderIdAndStatusNot(id, GoodsReceipt.Status.Applied).isEmpty())
                throw ApiException.conflict("receipt_pending", "A receipt on this order is still being applied to inventory.");
            order.cancel();
        });
    }

    /**
     * Records a receipt and adds its goods to inventory (FR-PROC-08..15).
     * 1. The receipt is saved as Pending before Inventory is called, so a crash or outage leaves a record to retry.
     * 2. Each line is sent with its own idempotency key, then marked applied in its own transaction.
     * 3. Sending the same Idempotency-Key again resumes a Pending/Failed receipt and never re-adds applied lines.
     */
    public GoodsReceipt receive(UUID orderId, String key, String location, String reference,
                                List<PurchaseOrder.LineRequest> lines, String actor, String authorization) {
        if (key == null || key.isBlank() || key.length() > 100)
            throw ApiException.badRequest("invalid_idempotency_key", "An Idempotency-Key header of at most 100 characters is required.");

        var receipt = tx.execute(s -> receipts.findByOrderIdAndReceiptKey(orderId, key)
                .orElseGet(() -> open(orderId, key, location, reference, lines, actor)));
        if (receipt.status == GoodsReceipt.Status.Applied) return receipt;

        for (var line : receipt.lines) {
            if (line.applied) continue;
            var result = inventory.stockIn(line.productId, receipt.location, line.quantity,
                    receipt.reference != null ? receipt.reference : "PO " + orderId, receipt.inventoryKey(line), authorization);
            if (!result.ok()) {
                tx.executeWithoutResult(s -> markFailed(receipt.id, result.error()));
                var retry = " Receipt " + receipt.id + " was kept; send the same request again to retry.";
                throw result.rejected()
                        ? ApiException.conflict("inventory_rejected", result.error() + retry)
                        : new ApiException(HttpStatus.SERVICE_UNAVAILABLE, "inventory_unavailable", result.error() + retry);
            }
            tx.executeWithoutResult(s -> markApplied(receipt.id, line.id));
        }
        return tx.execute(s -> {
            var done = receipts.findById(receipt.id).orElseThrow();
            done.status = GoodsReceipt.Status.Applied;
            done.lastError = null;
            return receipts.save(done);
        });
    }

    private GoodsReceipt open(UUID orderId, String key, String location, String reference, List<PurchaseOrder.LineRequest> lines, String actor) {
        var order = get(orderId);
        Map<UUID, Integer> pending = receipts.findByOrderIdAndStatusNot(orderId, GoodsReceipt.Status.Applied).stream()
                .flatMap(r -> r.lines.stream()).filter(l -> !l.applied)
                .collect(Collectors.groupingBy(l -> l.orderLineId, Collectors.summingInt(l -> l.quantity)));
        var planned = order.planReceipt(lines, pending);
        var receipt = new GoodsReceipt(orderId, key, location, reference, actor, planned);
        orders.save(order);
        return receipts.save(receipt);
    }

    private void markApplied(UUID receiptId, UUID lineId) {
        var receipt = receipts.findById(receiptId).orElseThrow();
        var line = receipt.lines.stream().filter(l -> l.id.equals(lineId)).findFirst().orElseThrow();
        if (line.applied) return; // a concurrent retry got here first
        line.applied = true;
        var order = get(receipt.orderId);
        order.recordReceived(line.orderLineId, line.quantity);
        orders.save(order);
        receipts.save(receipt);
    }

    private void markFailed(UUID receiptId, String error) {
        var receipt = receipts.findById(receiptId).orElseThrow();
        receipt.status = GoodsReceipt.Status.Failed;
        receipt.lastError = error.length() > 1000 ? error.substring(0, 1000) : error;
        receipts.save(receipt);
    }

    private PurchaseOrder change(UUID id, java.util.function.Consumer<PurchaseOrder> action) {
        return tx.execute(s -> {
            var order = get(id);
            action.accept(order);
            return orders.save(order);
        });
    }
}
