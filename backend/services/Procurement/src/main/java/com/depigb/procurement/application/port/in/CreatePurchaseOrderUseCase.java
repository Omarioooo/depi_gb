package com.depigb.procurement.application.port.in;

import com.depigb.procurement.application.model.Actor;
import com.depigb.procurement.domain.model.PurchaseOrder;

/** Creates a Draft purchase order. */
public interface CreatePurchaseOrderUseCase {

    PurchaseOrder create(CreatePurchaseOrderCommand command, Actor actor);
}
