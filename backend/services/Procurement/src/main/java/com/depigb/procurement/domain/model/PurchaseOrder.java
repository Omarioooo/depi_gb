package com.depigb.procurement.domain.model;

import com.depigb.procurement.domain.exception.AccessDenied;
import com.depigb.procurement.domain.exception.DuplicateProductLine;
import com.depigb.procurement.domain.exception.InvalidQuantity;
import com.depigb.procurement.domain.exception.OrderNotEditable;
import java.math.BigDecimal;
import java.time.Instant;
import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import java.util.Objects;
import java.util.Set;
import java.util.UUID;

/**
 * Purchase order aggregate.
 *
 * <p>A Draft is created from a supplier and one or more requested lines. Only
 * Drafts may be edited, and editing is limited to the creator or a Manager.
 * The aggregate is immutable: mutations return a new instance.</p>
 */
public record PurchaseOrder(
        UUID id,
        UUID supplierId,
        PurchaseOrderStatus status,
        String createdBy,
        Instant createdAt,
        Instant updatedAt,
        Instant submittedAt,
        Instant approvedAt,
        Instant cancelledAt,
        Instant completedAt,
        long version,
        List<PurchaseOrderLine> lines) {

    public PurchaseOrder {
        Objects.requireNonNull(id, "id is required");
        Objects.requireNonNull(supplierId, "supplierId is required");
        Objects.requireNonNull(status, "status is required");
        Objects.requireNonNull(createdBy, "createdBy is required");
        Objects.requireNonNull(createdAt, "createdAt is required");
        Objects.requireNonNull(updatedAt, "updatedAt is required");
        lines = List.copyOf(Objects.requireNonNull(lines, "lines are required"));
        if (createdBy.isBlank()) {
            throw new IllegalArgumentException("createdBy must not be blank");
        }
        if (lines.isEmpty()) {
            throw new IllegalArgumentException("at least one line is required");
        }
        if (lines.stream().anyMatch(line -> !id.equals(line.purchaseOrderId()))) {
            throw new IllegalArgumentException("every line must belong to the order");
        }
        if (version < 0) {
            throw new IllegalArgumentException("version must not be negative");
        }
    }

    /**
     * Creates a new Draft order. The caller owns ID and clock generation so the
     * application service stays in control of identity.
     */
    public static PurchaseOrder create(
            UUID id,
            UUID supplierId,
            String createdBy,
            List<PurchaseOrderLineDraft> lineDrafts,
            Instant now) {
        Objects.requireNonNull(id, "id is required");
        Objects.requireNonNull(supplierId, "supplierId is required");
        Objects.requireNonNull(createdBy, "createdBy is required");
        Objects.requireNonNull(now, "now is required");
        return new PurchaseOrder(
                id,
                supplierId,
                PurchaseOrderStatus.DRAFT,
                createdBy,
                now,
                now,
                null,
                null,
                null,
                null,
                0,
                buildLines(id, lineDrafts, List.of(), now));
    }

    /** Returns a new order whose supplier and full line set are replaced. */
    public PurchaseOrder replaceLines(List<PurchaseOrderLineDraft> lineDrafts, Instant now) {
        return replaceDetails(supplierId, lineDrafts, now);
    }

    /** Returns a new order with a new supplier and a replaced line set. */
    public PurchaseOrder replaceDetails(
            UUID newSupplierId, List<PurchaseOrderLineDraft> lineDrafts, Instant now) {
        assertEditable();
        Objects.requireNonNull(newSupplierId, "supplierId is required");
        Objects.requireNonNull(now, "now is required");
        return new PurchaseOrder(
                id,
                newSupplierId,
                status,
                createdBy,
                createdAt,
                now,
                submittedAt,
                approvedAt,
                cancelledAt,
                completedAt,
                version,
                buildLines(id, lineDrafts, lines, now));
    }

    /** Returns a new order with one more line, rejecting duplicate products. */
    public PurchaseOrder addLine(PurchaseOrderLineDraft lineDraft, Instant now) {
        assertEditable();
        Objects.requireNonNull(now, "now is required");
        Objects.requireNonNull(lineDraft, "line is required");
        UUID productId = Objects.requireNonNull(lineDraft.productId(), "productId is required");
        BigDecimal quantity = lineDraft.quantity();
        if (quantity.signum() <= 0) {
            throw new InvalidQuantity("quantity must be greater than zero");
        }
        if (lines.stream().anyMatch(existing -> existing.productId().equals(productId))) {
            throw new DuplicateProductLine();
        }
        List<PurchaseOrderLine> updatedLines = new ArrayList<>(lines);
        updatedLines.add(new PurchaseOrderLine(
                UUID.randomUUID(), id, productId, quantity, BigDecimal.ZERO, now, now, 0));
        return new PurchaseOrder(
                id,
                supplierId,
                status,
                createdBy,
                createdAt,
                now,
                submittedAt,
                approvedAt,
                cancelledAt,
                completedAt,
                version,
                updatedLines);
    }

    public void assertEditable() {
        if (status != PurchaseOrderStatus.DRAFT) {
            throw new OrderNotEditable();
        }
    }

    public boolean isOwnedBy(String userId) {
        return createdBy.equals(userId);
    }

    /**
     * Enforces the creator-or-Manager edit rule after confirming the order is a
     * Draft. Access is checked before editability so non-owners cannot probe the
     * status of an order.
     */
    public void assertEditableBy(String userId, boolean manager) {
        Objects.requireNonNull(userId, "userId is required");
        if (!manager && !isOwnedBy(userId)) {
            throw new AccessDenied();
        }
        assertEditable();
    }

    /**
     * Builds the requested line set, keeping line identity for products that
     * already exist. Reusing IDs avoids a delete/insert race on the database
     * uniqueness constraint and preserves received quantities on later edits.
     */
    private static List<PurchaseOrderLine> buildLines(
            UUID orderId,
            List<PurchaseOrderLineDraft> lineDrafts,
            List<PurchaseOrderLine> existingLines,
            Instant now) {
        Objects.requireNonNull(lineDrafts, "lines are required");
        if (lineDrafts.isEmpty()) {
            throw new IllegalArgumentException("at least one line is required");
        }
        Set<UUID> productIds = new HashSet<>();
        List<PurchaseOrderLine> result = new ArrayList<>(lineDrafts.size());
        for (PurchaseOrderLineDraft draft : lineDrafts) {
            Objects.requireNonNull(draft, "line is required");
            UUID productId = Objects.requireNonNull(draft.productId(), "productId is required");
            if (!productIds.add(productId)) {
                throw new DuplicateProductLine();
            }
            BigDecimal quantity = draft.quantity();
            if (quantity.signum() <= 0) {
                throw new InvalidQuantity("quantity must be greater than zero");
            }
            PurchaseOrderLine existing = existingLines.stream()
                    .filter(line -> line.productId().equals(productId))
                    .findFirst()
                    .orElse(null);
            if (existing == null) {
                result.add(new PurchaseOrderLine(
                        UUID.randomUUID(), orderId, productId, quantity, BigDecimal.ZERO, now, now, 0));
            } else {
                result.add(new PurchaseOrderLine(
                        existing.id(),
                        orderId,
                        productId,
                        quantity,
                        existing.receivedQuantity(),
                        existing.createdAt(),
                        now,
                        existing.version()));
            }
        }
        return List.copyOf(result);
    }
}
