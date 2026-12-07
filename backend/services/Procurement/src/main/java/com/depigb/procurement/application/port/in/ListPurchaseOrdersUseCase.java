package com.depigb.procurement.application.port.in;

import com.depigb.procurement.application.model.PageResult;
import com.depigb.procurement.domain.model.PurchaseOrder;

/** Lists purchase orders with stable pagination. */
public interface ListPurchaseOrdersUseCase {

    PageResult<PurchaseOrder> list(int page, int size);
}
