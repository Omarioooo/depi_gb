package com.depigb.procurement.application.port.in;

import com.depigb.procurement.domain.model.PurchaseOrderLineDraft;
import java.util.List;
import java.util.Objects;
import java.util.UUID;

/** Input required to replace a Draft order's supplier and full line set. */
public record UpdatePurchaseOrderCommand(
        UUID supplierId, List<PurchaseOrderLineDraft> lines) {

    public UpdatePurchaseOrderCommand {
        Objects.requireNonNull(supplierId, "supplierId is required");
        lines = List.copyOf(Objects.requireNonNull(lines, "lines are required"));
    }
}
