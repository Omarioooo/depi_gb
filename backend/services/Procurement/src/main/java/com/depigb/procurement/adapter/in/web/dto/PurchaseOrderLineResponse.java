package com.depigb.procurement.adapter.in.web.dto;

import java.math.BigDecimal;
import java.util.UUID;

/** One line of a purchase order as returned by the API. */
public record PurchaseOrderLineResponse(
        UUID id,
        UUID productId,
        BigDecimal orderedQuantity,
        BigDecimal receivedQuantity) {
}
