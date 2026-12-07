package com.depigb.procurement.application.service;

import com.depigb.procurement.application.model.Actor;
import com.depigb.procurement.application.model.PageResult;
import com.depigb.procurement.application.port.in.CreatePurchaseOrderCommand;
import com.depigb.procurement.application.port.in.CreatePurchaseOrderUseCase;
import com.depigb.procurement.application.port.in.GetPurchaseOrderUseCase;
import com.depigb.procurement.application.port.in.ListPurchaseOrdersUseCase;
import com.depigb.procurement.application.port.in.UpdatePurchaseOrderCommand;
import com.depigb.procurement.application.port.in.UpdatePurchaseOrderUseCase;
import com.depigb.procurement.application.port.out.PurchaseOrderRepositoryPort;
import com.depigb.procurement.domain.exception.AccessDenied;
import com.depigb.procurement.domain.exception.OrderNotFound;
import com.depigb.procurement.domain.model.PurchaseOrder;
import java.time.Instant;
import java.util.Objects;
import java.util.UUID;
import org.springframework.stereotype.Service;

/**
 * Draft purchase order use cases.
 *
 * <p>Authorization is enforced here as well as in the web adapter: creating
 * requires the Manager role, and editing requires the creator or a Manager.
 * Later status transitions are intentionally out of scope.</p>
 */
@Service
public class PurchaseOrderService
        implements CreatePurchaseOrderUseCase,
                UpdatePurchaseOrderUseCase,
                GetPurchaseOrderUseCase,
                ListPurchaseOrdersUseCase {

    /** Maximum page size accepted by the list use case. */
    public static final int MAX_PAGE_SIZE = 100;

    private final PurchaseOrderRepositoryPort orders;

    public PurchaseOrderService(PurchaseOrderRepositoryPort orders) {
        this.orders = Objects.requireNonNull(orders, "orders is required");
    }

    @Override
    public PurchaseOrder create(CreatePurchaseOrderCommand command, Actor actor) {
        Objects.requireNonNull(command, "command is required");
        Objects.requireNonNull(actor, "actor is required");
        if (!actor.manager()) {
            throw new AccessDenied();
        }
        Instant now = Instant.now();
        PurchaseOrder order = PurchaseOrder.create(
                UUID.randomUUID(), command.supplierId(), actor.userId(), command.lines(), now);
        return orders.save(order);
    }

    @Override
    public PurchaseOrder update(
            UUID orderId, UpdatePurchaseOrderCommand command, Actor actor) {
        Objects.requireNonNull(command, "command is required");
        Objects.requireNonNull(actor, "actor is required");
        PurchaseOrder existing = get(orderId);
        existing.assertEditableBy(actor.userId(), actor.manager());
        PurchaseOrder updated = existing.replaceDetails(
                command.supplierId(), command.lines(), Instant.now());
        return orders.save(updated);
    }

    @Override
    public PurchaseOrder get(UUID orderId) {
        Objects.requireNonNull(orderId, "orderId is required");
        return orders.findById(orderId).orElseThrow(OrderNotFound::new);
    }

    @Override
    public PageResult<PurchaseOrder> list(int page, int size) {
        if (page < 0) {
            throw new IllegalArgumentException("page must not be negative");
        }
        if (size < 1 || size > MAX_PAGE_SIZE) {
            throw new IllegalArgumentException("size must be between 1 and " + MAX_PAGE_SIZE);
        }
        return orders.findPage(page, size);
    }
}
