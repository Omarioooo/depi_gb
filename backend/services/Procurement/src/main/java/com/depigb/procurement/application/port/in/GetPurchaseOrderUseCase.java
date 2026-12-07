package com.depigb.procurement.application.port.in;

import com.depigb.procurement.domain.model.PurchaseOrder;
import java.util.UUID;

/** Retrieves one purchase order with its lines. */
public interface GetPurchaseOrderUseCase {

    PurchaseOrder get(UUID orderId);
}
