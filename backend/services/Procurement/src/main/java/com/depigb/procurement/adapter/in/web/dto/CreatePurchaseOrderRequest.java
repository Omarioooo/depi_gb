package com.depigb.procurement.adapter.in.web.dto;

import jakarta.validation.Valid;
import jakarta.validation.constraints.NotEmpty;
import jakarta.validation.constraints.NotNull;
import java.util.List;
import java.util.UUID;

/** Request body for creating a Draft purchase order. */
public record CreatePurchaseOrderRequest(
        @NotNull(message = "supplierId is required") UUID supplierId,
        @NotEmpty(message = "at least one line is required") @Valid
                List<PurchaseOrderLineRequest> lines) {
}
