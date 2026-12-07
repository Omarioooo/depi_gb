package com.depigb.procurement.application.port.in;

import com.depigb.procurement.application.model.Actor;
import com.depigb.procurement.domain.model.PurchaseOrder;
import java.util.UUID;

/** Edits a Draft purchase order. */
public interface UpdatePurchaseOrderUseCase {

    PurchaseOrder update(UUID orderId, UpdatePurchaseOrderCommand command, Actor actor);
}
