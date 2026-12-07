package com.depigb.procurement.adapter.in.web;

import com.depigb.procurement.adapter.in.web.dto.CreatePurchaseOrderRequest;
import com.depigb.procurement.adapter.in.web.dto.PageResponse;
import com.depigb.procurement.adapter.in.web.dto.PurchaseOrderLineRequest;
import com.depigb.procurement.adapter.in.web.dto.PurchaseOrderLineResponse;
import com.depigb.procurement.adapter.in.web.dto.PurchaseOrderResponse;
import com.depigb.procurement.adapter.in.web.dto.UpdatePurchaseOrderRequest;
import com.depigb.procurement.adapter.in.web.security.Role;
import com.depigb.procurement.adapter.in.web.security.UserContext;
import com.depigb.procurement.application.model.Actor;
import com.depigb.procurement.application.model.PageResult;
import com.depigb.procurement.application.port.in.CreatePurchaseOrderCommand;
import com.depigb.procurement.application.port.in.UpdatePurchaseOrderCommand;
import com.depigb.procurement.domain.model.PurchaseOrder;
import com.depigb.procurement.domain.model.PurchaseOrderLine;
import com.depigb.procurement.domain.model.PurchaseOrderLineDraft;
import org.springframework.stereotype.Component;

/** Translates between HTTP DTOs, application commands, and the domain model. */
@Component
public class PurchaseOrderWebMapper {

    public CreatePurchaseOrderCommand toCreateCommand(CreatePurchaseOrderRequest request) {
        return new CreatePurchaseOrderCommand(
                request.supplierId(), request.lines().stream().map(this::toDraft).toList());
    }

    public UpdatePurchaseOrderCommand toUpdateCommand(UpdatePurchaseOrderRequest request) {
        return new UpdatePurchaseOrderCommand(
                request.supplierId(), request.lines().stream().map(this::toDraft).toList());
    }

    public Actor toActor(UserContext context) {
        return new Actor(context.userId(), context.hasRole(Role.MANAGER));
    }

    public PurchaseOrderResponse toResponse(PurchaseOrder order) {
        return new PurchaseOrderResponse(
                order.id(),
                order.supplierId(),
                order.status(),
                order.createdBy(),
                order.createdAt(),
                order.updatedAt(),
                order.version(),
                order.lines().stream().map(this::toLineResponse).toList());
    }

    public PageResponse<PurchaseOrderResponse> toPageResponse(
            PageResult<PurchaseOrder> page) {
        return new PageResponse<>(
                page.content().stream().map(this::toResponse).toList(),
                page.page(),
                page.size(),
                page.totalElements(),
                page.totalPages());
    }

    private PurchaseOrderLineDraft toDraft(PurchaseOrderLineRequest line) {
        return new PurchaseOrderLineDraft(line.productId(), line.quantity());
    }

    private PurchaseOrderLineResponse toLineResponse(PurchaseOrderLine line) {
        return new PurchaseOrderLineResponse(
                line.id(), line.productId(), line.orderedQuantity(), line.receivedQuantity());
    }
}
