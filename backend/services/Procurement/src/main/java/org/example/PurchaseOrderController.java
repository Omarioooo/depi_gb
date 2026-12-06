package org.example;

import com.fasterxml.jackson.annotation.JsonUnwrapped;
import java.net.URI;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpHeaders;
import org.springframework.http.ResponseEntity;
import org.springframework.security.core.Authentication;
import org.springframework.web.bind.annotation.*;

/** Who may call what is set in SecurityConfig. */
@RestController
@RequestMapping("/api/purchase-orders")
public class PurchaseOrderController {
    public record CreateOrderRequest(UUID supplierId, String notes, List<PurchaseOrder.LineRequest> lines) {}

    public record ReceiveRequest(String location, String reference, List<PurchaseOrder.LineRequest> lines) {}

    public record PageResponse<T>(List<T> items, int page, int pageSize, long totalCount) {}

    public record OrderDetails(@JsonUnwrapped PurchaseOrder order, List<GoodsReceipt> receipts) {}

    private final ProcurementService service;

    public PurchaseOrderController(ProcurementService service) {
        this.service = service;
    }

    @PostMapping
    public ResponseEntity<PurchaseOrder> create(@RequestBody CreateOrderRequest request, Authentication user) {
        var order = service.create(request.supplierId(), request.notes(), request.lines(), user.getName());
        return ResponseEntity.created(URI.create("/api/purchase-orders/" + order.id)).body(order);
    }

    @GetMapping
    public PageResponse<PurchaseOrder> search(
            @RequestParam(required = false) UUID supplierId,
            @RequestParam(required = false) String status,
            @RequestParam(required = false) LocalDate from,
            @RequestParam(required = false) LocalDate to,
            @RequestParam(defaultValue = "1") int page,
            @RequestParam(defaultValue = "20") int pageSize) {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            throw ApiException.badRequest("invalid_pagination", "Page must be positive and pageSize must be between 1 and 100.");
        if (from != null && to != null && from.isAfter(to))
            throw ApiException.badRequest("invalid_date_range", "from must not be after to.");
        var result = service.search(supplierId, parseStatus(status), from, to, page, pageSize);
        return new PageResponse<>(result.getContent(), page, pageSize, result.getTotalElements());
    }

    @GetMapping("/{id}")
    public OrderDetails get(@PathVariable UUID id) {
        return new OrderDetails(service.get(id), service.receiptsOf(id));
    }

    @PostMapping("/{id}/submit")
    public PurchaseOrder submit(@PathVariable UUID id) {
        return service.submit(id);
    }

    @PostMapping("/{id}/approve")
    public PurchaseOrder approve(@PathVariable UUID id, Authentication user) {
        return service.approve(id, user.getName());
    }

    @PostMapping("/{id}/cancel")
    public PurchaseOrder cancel(@PathVariable UUID id) {
        return service.cancel(id);
    }

    @PostMapping("/{id}/receipts")
    public GoodsReceipt receive(
            @PathVariable UUID id,
            @RequestBody ReceiveRequest request,
            @RequestHeader(name = "Idempotency-Key", required = false) String key,
            @RequestHeader(HttpHeaders.AUTHORIZATION) String authorization,
            Authentication user) {
        return service.receive(id, key, request.location(), request.reference(), request.lines(), user.getName(), authorization);
    }

    private static PurchaseOrder.Status parseStatus(String status) {
        if (status == null || status.isBlank()) return null;
        try {
            return PurchaseOrder.Status.valueOf(status.trim());
        } catch (IllegalArgumentException e) {
            throw ApiException.badRequest("invalid_status", "status must be one of: Draft, Submitted, Approved, PartiallyReceived, Completed, Cancelled.");
        }
    }
}
