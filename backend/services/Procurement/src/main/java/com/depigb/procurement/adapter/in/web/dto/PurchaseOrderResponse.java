package com.depigb.procurement.adapter.in.web.dto;

import com.depigb.procurement.domain.model.PurchaseOrderStatus;
import java.time.Instant;
import java.util.List;
import java.util.UUID;

/** Purchase order representation returned by the API. */
public record PurchaseOrderResponse(
        UUID id,
        UUID supplierId,
        PurchaseOrderStatus status,
        String createdBy,
        Instant createdAt,
        Instant updatedAt,
        long version,
        List<PurchaseOrderLineResponse> lines) {
}
