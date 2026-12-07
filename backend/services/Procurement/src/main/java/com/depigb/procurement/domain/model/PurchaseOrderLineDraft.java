package com.depigb.procurement.domain.model;

import java.math.BigDecimal;
import java.util.Objects;
import java.util.UUID;

/**
 * Incoming line data used when a Draft is created or its lines are replaced.
 *
 * <p>An order line ID, timestamps, and received quantity are owned by the
 * aggregate; only the product and requested quantity come from the caller.</p>
 */
public record PurchaseOrderLineDraft(UUID productId, BigDecimal quantity) {

    public PurchaseOrderLineDraft {
        Objects.requireNonNull(productId, "productId is required");
        Objects.requireNonNull(quantity, "quantity is required");
    }
}
