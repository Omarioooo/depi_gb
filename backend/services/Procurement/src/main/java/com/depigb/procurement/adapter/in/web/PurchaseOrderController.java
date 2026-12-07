package com.depigb.procurement.adapter.in.web;

import com.depigb.procurement.adapter.in.web.dto.CreatePurchaseOrderRequest;
import com.depigb.procurement.adapter.in.web.dto.PageResponse;
import com.depigb.procurement.adapter.in.web.dto.PurchaseOrderResponse;
import com.depigb.procurement.adapter.in.web.dto.UpdatePurchaseOrderRequest;
import com.depigb.procurement.adapter.in.web.security.AuthorizationRules;
import com.depigb.procurement.adapter.in.web.security.UserContext;
import com.depigb.procurement.application.model.Actor;
import com.depigb.procurement.application.port.in.CreatePurchaseOrderUseCase;
import com.depigb.procurement.application.port.in.GetPurchaseOrderUseCase;
import com.depigb.procurement.application.port.in.ListPurchaseOrdersUseCase;
import com.depigb.procurement.application.port.in.UpdatePurchaseOrderUseCase;
import com.depigb.procurement.domain.model.PurchaseOrder;
import jakarta.validation.Valid;
import jakarta.validation.constraints.Max;
import jakarta.validation.constraints.Min;
import java.net.URI;
import java.util.UUID;
import org.springframework.http.ResponseEntity;
import org.springframework.validation.annotation.Validated;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestAttribute;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

/**
 * Draft purchase order endpoints.
 *
 * <p>Role checks run here before the use case, and the service repeats the
 * business rules so the application remains safe for non-HTTP callers.</p>
 */
@RestController
@Validated
@RequestMapping(PurchaseOrderController.BASE_PATH)
public class PurchaseOrderController {

    public static final String BASE_PATH = "/api/v1/procurement/purchase-orders";
    public static final int DEFAULT_PAGE_SIZE = 20;
    public static final int MAX_PAGE_SIZE = 100;

    private final CreatePurchaseOrderUseCase createOrder;
    private final UpdatePurchaseOrderUseCase updateOrder;
    private final GetPurchaseOrderUseCase getOrder;
    private final ListPurchaseOrdersUseCase listOrders;
    private final PurchaseOrderWebMapper mapper;
    private final AuthorizationRules rules;

    public PurchaseOrderController(
            CreatePurchaseOrderUseCase createOrder,
            UpdatePurchaseOrderUseCase updateOrder,
            GetPurchaseOrderUseCase getOrder,
            ListPurchaseOrdersUseCase listOrders,
            PurchaseOrderWebMapper mapper,
            AuthorizationRules rules) {
        this.createOrder = createOrder;
        this.updateOrder = updateOrder;
        this.getOrder = getOrder;
        this.listOrders = listOrders;
        this.mapper = mapper;
        this.rules = rules;
    }

    @PostMapping
    public ResponseEntity<PurchaseOrderResponse> create(
            @Valid @RequestBody CreatePurchaseOrderRequest request,
            @RequestAttribute(UserContext.REQUEST_ATTRIBUTE) UserContext context) {
        rules.require(context, AuthorizationRules.Operation.CREATE_DRAFT);
        Actor actor = mapper.toActor(context);
        PurchaseOrder order = createOrder.create(mapper.toCreateCommand(request), actor);
        URI location = URI.create(BASE_PATH + "/" + order.id());
        return ResponseEntity.created(location).body(mapper.toResponse(order));
    }

    @GetMapping("/{orderId}")
    public PurchaseOrderResponse get(
            @PathVariable UUID orderId,
            @RequestAttribute(UserContext.REQUEST_ATTRIBUTE) UserContext context) {
        rules.require(context, AuthorizationRules.Operation.READ_ORDERS);
        return mapper.toResponse(getOrder.get(orderId));
    }

    @GetMapping
    public PageResponse<PurchaseOrderResponse> list(
            @RequestParam(defaultValue = "0") @Min(0) int page,
            @RequestParam(defaultValue = "20")
                    @Min(1)
                    @Max(MAX_PAGE_SIZE)
                    int size,
            @RequestAttribute(UserContext.REQUEST_ATTRIBUTE) UserContext context) {
        rules.require(context, AuthorizationRules.Operation.READ_ORDERS);
        return mapper.toPageResponse(listOrders.list(page, size));
    }

    @PutMapping("/{orderId}")
    public PurchaseOrderResponse update(
            @PathVariable UUID orderId,
            @Valid @RequestBody UpdatePurchaseOrderRequest request,
            @RequestAttribute(UserContext.REQUEST_ATTRIBUTE) UserContext context) {
        rules.require(context, AuthorizationRules.Operation.EDIT_DRAFT);
        Actor actor = mapper.toActor(context);
        return mapper.toResponse(
                updateOrder.update(orderId, mapper.toUpdateCommand(request), actor));
    }
}
