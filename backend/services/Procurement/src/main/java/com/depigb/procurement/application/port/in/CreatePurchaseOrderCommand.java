package com.depigb.procurement.application.port.in;

import com.depigb.procurement.domain.model.PurchaseOrderLineDraft;
import java.util.List;
import java.util.Objects;
import java.util.UUID;

/** Input required to create a Draft purchase order. */
public record CreatePurchaseOrderCommand(
        UUID supplierId, List<PurchaseOrderLineDraft> lines) {

    public CreatePurchaseOrderCommand {
        Objects.requireNonNull(supplierId, "supplierId is required");
        lines = List.copyOf(Objects.requireNonNull(lines, "lines are required"));
    }
}
