package org.example;

import com.fasterxml.jackson.annotation.JsonIgnore;
import jakarta.persistence.*;
import java.time.Instant;
import java.util.*;

/**
 * A purchase order and its lifecycle rules (FR-PROC-04/05):
 * Draft -> Submitted -> Approved -> PartiallyReceived -> Completed, or Cancelled before any goods arrive.
 */
@Entity
@Table(name = "purchase_orders")
public class PurchaseOrder {
    public enum Status { Draft, Submitted, Approved, PartiallyReceived, Completed, Cancelled }

    /** One requested product and quantity; quantityReceived counts only receipts already applied to inventory. */
    public record LineRequest(UUID productId, Integer quantity) {}

    @Id
    public UUID id = UUID.randomUUID();
    public UUID supplierId;
    @Enumerated(EnumType.STRING)
    public Status status = Status.Draft;
    public String notes;
    public String createdBy;
    public Instant createdAt = Instant.now();
    public Instant updatedAt = createdAt;
    public String approvedBy;
    public Instant approvedAt;

    @Version
    @JsonIgnore
    public long version;

    @OneToMany(cascade = CascadeType.ALL, orphanRemoval = true, fetch = FetchType.EAGER)
    @JoinColumn(name = "order_id", nullable = false, updatable = false)
    @OrderBy("lineNo")
    public List<PurchaseOrderLine> lines = new ArrayList<>();

    protected PurchaseOrder() {}

    public PurchaseOrder(UUID supplierId, String notes, List<LineRequest> lines, String createdBy) {
        if (supplierId == null) throw ApiException.badRequest("invalid_supplier", "SupplierId is required.");
        if (notes != null && notes.length() > 1000)
            throw ApiException.badRequest("invalid_notes", "Notes must be at most 1000 characters.");
        if (lines == null || lines.isEmpty() || lines.size() > 100)
            throw ApiException.badRequest("invalid_lines", "An order needs between 1 and 100 lines.");
        var seen = new HashSet<UUID>();
        for (var line : lines) {
            if (line == null || line.productId() == null)
                throw ApiException.badRequest("invalid_product", "Every line needs a productId.");
            if (!seen.add(line.productId()))
                throw ApiException.badRequest("duplicate_product", "Each product may appear on only one line.");
            if (line.quantity() == null || line.quantity() < 1 || line.quantity() > 1_000_000)
                throw ApiException.badRequest("invalid_quantity", "Quantity must be between 1 and 1,000,000.");
            this.lines.add(new PurchaseOrderLine(this.lines.size() + 1, line.productId(), line.quantity()));
        }
        this.supplierId = supplierId;
        this.notes = notes == null || notes.isBlank() ? null : notes.trim();
        this.createdBy = createdBy;
    }

    public void submit() {
        move(Status.Submitted, "submitted", Status.Draft);
    }

    public void approve(String actor) {
        move(Status.Approved, "approved", Status.Submitted);
        approvedBy = actor;
        approvedAt = Instant.now();
    }

    public void cancel() {
        move(Status.Cancelled, "cancelled", Status.Draft, Status.Submitted, Status.Approved);
    }

    /**
     * Checks a receipt against what is still open on each line (FR-PROC-08/09).
     * pendingByLine holds quantities of earlier receipts that are not yet applied, so they cannot be received twice.
     */
    public List<GoodsReceiptLine> planReceipt(List<LineRequest> requested, Map<UUID, Integer> pendingByLine) {
        if (status != Status.Approved && status != Status.PartiallyReceived)
            throw ApiException.conflict("invalid_status", "Goods can be received only on approved orders; this one is " + status + ".");
        if (requested == null || requested.isEmpty())
            throw ApiException.badRequest("invalid_lines", "A receipt needs at least one line.");

        var planned = new ArrayList<GoodsReceiptLine>();
        var seen = new HashSet<UUID>();
        for (var request : requested) {
            if (request == null || request.productId() == null || !seen.add(request.productId()))
                throw ApiException.badRequest("invalid_product", "Every line needs a distinct productId.");
            var line = lines.stream().filter(l -> l.productId.equals(request.productId())).findFirst()
                    .orElseThrow(() -> ApiException.badRequest("product_not_on_order", "Product " + request.productId() + " is not on this order."));
            if (request.quantity() == null || request.quantity() < 1)
                throw ApiException.badRequest("invalid_quantity", "Received quantity must be at least 1.");
            int open = line.quantityOrdered - line.quantityReceived - pendingByLine.getOrDefault(line.id, 0);
            if (request.quantity() > open)
                throw ApiException.conflict("over_receipt", "Only " + open + " more of product " + line.productId + " can be received.");
            planned.add(new GoodsReceiptLine(line.id, line.productId, request.quantity()));
        }
        updatedAt = Instant.now(); // changes the row so @Version stops two receipts from both passing this check
        return planned;
    }

    /** Called once inventory confirmed the stock-in for one receipt line. */
    public void recordReceived(UUID lineId, int quantity) {
        var line = lines.stream().filter(l -> l.id.equals(lineId)).findFirst().orElseThrow();
        line.quantityReceived += quantity;
        status = lines.stream().allMatch(l -> l.quantityReceived >= l.quantityOrdered) ? Status.Completed : Status.PartiallyReceived;
        updatedAt = Instant.now();
    }

    private void move(Status to, String verb, Status... allowedFrom) {
        if (!Arrays.asList(allowedFrom).contains(status))
            throw ApiException.conflict("invalid_transition", "A " + status + " order cannot be " + verb + ".");
        status = to;
        updatedAt = Instant.now();
    }
}
