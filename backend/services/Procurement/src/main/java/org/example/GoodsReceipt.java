package org.example;

import com.fasterxml.jackson.annotation.JsonIgnore;
import jakarta.persistence.*;
import java.time.Instant;
import java.util.*;

/**
 * One delivery recorded against an order (FR-PROC-11). It stays Pending or Failed until every line
 * is confirmed by Inventory, so a failed stock update is never shown as received (FR-PROC-15).
 */
@Entity
@Table(name = "goods_receipts")
public class GoodsReceipt {
    public enum Status { Pending, Applied, Failed }

    @Id
    public UUID id = UUID.randomUUID();
    public UUID orderId;
    /** The client's Idempotency-Key: the same key always means the same receipt (FR-PROC-12). */
    public String receiptKey;
    public String location;
    public String reference;
    public String receivedBy;
    public Instant receivedAt = Instant.now();
    @Enumerated(EnumType.STRING)
    public Status status = Status.Pending;
    public String lastError;

    @Version
    @JsonIgnore
    public long version;

    @OneToMany(cascade = CascadeType.ALL, fetch = FetchType.EAGER)
    @JoinColumn(name = "receipt_id", nullable = false, updatable = false)
    public List<GoodsReceiptLine> lines = new ArrayList<>();

    protected GoodsReceipt() {}

    public GoodsReceipt(UUID orderId, String receiptKey, String location, String reference, String receivedBy, List<GoodsReceiptLine> lines) {
        if (location == null || location.isBlank() || location.trim().length() > 100)
            throw ApiException.badRequest("invalid_location", "Location is required and must be at most 100 characters.");
        if (reference != null && reference.length() > 100)
            throw ApiException.badRequest("invalid_reference", "Reference must be at most 100 characters.");
        this.orderId = orderId;
        this.receiptKey = receiptKey;
        this.location = location.trim();
        this.reference = reference == null || reference.isBlank() ? null : reference.trim();
        this.receivedBy = receivedBy;
        this.lines.addAll(lines);
    }

    /** Inventory deduplicates on this key, so retrying a line never adds the stock twice. */
    public String inventoryKey(GoodsReceiptLine line) {
        return id + ":" + line.id;
    }
}
