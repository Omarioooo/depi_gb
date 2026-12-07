package com.depigb.procurement.application.port.out;

import com.depigb.procurement.application.model.PageResult;
import com.depigb.procurement.domain.model.PurchaseOrder;
import java.util.Optional;
import java.util.UUID;

public interface PurchaseOrderRepositoryPort {
    PurchaseOrder save(PurchaseOrder order);

    Optional<PurchaseOrder> findById(UUID id);

    /**
     * Returns one page ordered by {@code createdAt DESC, id ASC}.
     *
     * <p>Callers pass an already validated zero-based page index and a positive
     * page size.</p>
     */
    PageResult<PurchaseOrder> findPage(int page, int size);
}
