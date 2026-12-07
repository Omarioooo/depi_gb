package com.depigb.procurement.adapter.in.web.dto;

import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Positive;
import java.math.BigDecimal;
import java.util.UUID;

/** One requested product line on create or update. */
public record PurchaseOrderLineRequest(
        @NotNull(message = "productId is required") UUID productId,
        @NotNull(message = "quantity is required")
                @Positive(message = "quantity must be greater than zero")
                BigDecimal quantity) {
}
