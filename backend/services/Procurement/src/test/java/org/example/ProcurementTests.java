package org.example;

import static org.junit.jupiter.api.Assertions.*;
import static org.mockito.ArgumentMatchers.*;
import static org.mockito.Mockito.*;

import java.util.*;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.transaction.PlatformTransactionManager;
import org.springframework.transaction.support.TransactionTemplate;

/** State transitions, over-receipt, duplicate receipts and inventory failures (file-structure.md: ProcurementTests). */
class ProcurementTests {
    private static final UUID SUPPLIER = UUID.randomUUID();
    private static final UUID PRODUCT_A = UUID.randomUUID();
    private static final UUID PRODUCT_B = UUID.randomUUID();
    private static final String TOKEN = "Bearer token";

    private final Map<UUID, PurchaseOrder> orderStore = new HashMap<>();
    private final Map<UUID, GoodsReceipt> receiptStore = new LinkedHashMap<>();
    private final InventoryClient inventory = mock(InventoryClient.class);
    private ProcurementService service;

    private static PurchaseOrder.LineRequest line(UUID product, int quantity) {
        return new PurchaseOrder.LineRequest(product, quantity);
    }

    private static String code(Runnable action) {
        return assertThrows(ApiException.class, action::run).code;
    }

    @BeforeEach
    void setUp() {
        var orders = mock(PurchaseOrderRepository.class);
        when(orders.save(any())).thenAnswer(i -> { PurchaseOrder o = i.getArgument(0); orderStore.put(o.id, o); return o; });
        when(orders.findById(any())).thenAnswer(i -> Optional.ofNullable(orderStore.get(i.<UUID>getArgument(0))));

        var receipts = mock(GoodsReceiptRepository.class);
        when(receipts.save(any())).thenAnswer(i -> { GoodsReceipt r = i.getArgument(0); receiptStore.put(r.id, r); return r; });
        when(receipts.findById(any())).thenAnswer(i -> Optional.ofNullable(receiptStore.get(i.<UUID>getArgument(0))));
        when(receipts.findByOrderIdAndReceiptKey(any(), any())).thenAnswer(i -> receiptStore.values().stream()
                .filter(r -> r.orderId.equals(i.getArgument(0)) && r.receiptKey.equals(i.getArgument(1))).findFirst());
        when(receipts.findByOrderIdAndStatusNot(any(), any())).thenAnswer(i -> receiptStore.values().stream()
                .filter(r -> r.orderId.equals(i.getArgument(0)) && r.status != i.getArgument(1)).toList());

        when(inventory.stockIn(any(), any(), anyInt(), any(), any(), any())).thenReturn(InventoryClient.Result.OK);
        service = new ProcurementService(orders, receipts, inventory, new TransactionTemplate(mock(PlatformTransactionManager.class)));
    }

    private PurchaseOrder approvedOrder() {
        var order = service.create(SUPPLIER, null, List.of(line(PRODUCT_A, 10), line(PRODUCT_B, 5)), "manager");
        service.submit(order.id);
        return service.approve(order.id, "manager");
    }

    @Test
    void order_moves_through_its_lifecycle_and_rejects_invalid_transitions() {
        var order = service.create(SUPPLIER, "urgent", List.of(line(PRODUCT_A, 10)), "manager");
        assertEquals(PurchaseOrder.Status.Draft, order.status);

        assertEquals("invalid_transition", code(() -> service.approve(order.id, "manager")));
        service.submit(order.id);
        assertEquals("invalid_transition", code(() -> service.submit(order.id)));
        service.approve(order.id, "boss");
        assertEquals("boss", order.approvedBy);
        service.cancel(order.id);
        assertEquals(PurchaseOrder.Status.Cancelled, order.status);
        assertEquals("invalid_status", code(() -> service.receive(order.id, "k", "A-01", null, List.of(line(PRODUCT_A, 1)), "staff", TOKEN)));
    }

    @Test
    void invalid_orders_are_rejected() {
        assertEquals("invalid_lines", code(() -> service.create(SUPPLIER, null, List.of(), "m")));
        assertEquals("duplicate_product", code(() -> service.create(SUPPLIER, null, List.of(line(PRODUCT_A, 1), line(PRODUCT_A, 2)), "m")));
        assertEquals("invalid_quantity", code(() -> service.create(SUPPLIER, null, List.of(line(PRODUCT_A, 0)), "m")));
        assertEquals("invalid_supplier", code(() -> service.create(null, null, List.of(line(PRODUCT_A, 1)), "m")));
    }

    @Test
    void partial_then_full_receipts_complete_the_order_and_over_receipt_is_refused() {
        var order = approvedOrder();

        service.receive(order.id, "r1", "A-01", "DN-1", List.of(line(PRODUCT_A, 4)), "staff", TOKEN);
        assertEquals(PurchaseOrder.Status.PartiallyReceived, order.status);

        assertEquals("over_receipt", code(() -> service.receive(order.id, "r2", "A-01", null, List.of(line(PRODUCT_A, 7)), "staff", TOKEN)));
        assertEquals("product_not_on_order", code(() -> service.receive(order.id, "r2", "A-01", null, List.of(line(UUID.randomUUID(), 1)), "staff", TOKEN)));

        service.receive(order.id, "r3", "A-01", null, List.of(line(PRODUCT_A, 6), line(PRODUCT_B, 5)), "staff", TOKEN);
        assertEquals(PurchaseOrder.Status.Completed, order.status);
        assertEquals("invalid_transition", code(() -> service.cancel(order.id)));
    }

    @Test
    void repeating_a_receipt_with_the_same_key_adds_stock_once() {
        var order = approvedOrder();

        var first = service.receive(order.id, "same", "A-01", null, List.of(line(PRODUCT_A, 4)), "staff", TOKEN);
        var second = service.receive(order.id, "same", "A-01", null, List.of(line(PRODUCT_A, 4)), "staff", TOKEN);

        assertEquals(first.id, second.id);
        assertEquals(4, order.lines.get(0).quantityReceived);
        verify(inventory, times(1)).stockIn(any(), any(), anyInt(), any(), any(), any());
    }

    @Test
    void inventory_outage_keeps_the_receipt_failed_and_a_retry_applies_only_the_missing_line() {
        var order = approvedOrder();
        when(inventory.stockIn(eq(PRODUCT_B), any(), anyInt(), any(), any(), any()))
                .thenReturn(new InventoryClient.Result(false, false, "Inventory service is unavailable."))
                .thenReturn(InventoryClient.Result.OK);

        var error = assertThrows(ApiException.class, () ->
                service.receive(order.id, "k1", "A-01", null, List.of(line(PRODUCT_A, 2), line(PRODUCT_B, 3)), "staff", TOKEN));
        assertEquals("inventory_unavailable", error.code);
        var receipt = receiptStore.values().iterator().next();
        assertEquals(GoodsReceipt.Status.Failed, receipt.status);
        assertEquals(2, order.lines.get(0).quantityReceived);
        assertEquals(0, order.lines.get(1).quantityReceived);

        // The failed receipt still holds its quantity, so it cannot be received a second time under a new key.
        assertEquals("over_receipt", code(() -> service.receive(order.id, "k2", "A-01", null, List.of(line(PRODUCT_B, 3)), "staff", TOKEN)));

        var retried = service.receive(order.id, "k1", "A-01", null, List.of(line(PRODUCT_A, 2), line(PRODUCT_B, 3)), "staff", TOKEN);
        assertEquals(GoodsReceipt.Status.Applied, retried.status);
        assertEquals(3, order.lines.get(1).quantityReceived);
        verify(inventory, times(1)).stockIn(eq(PRODUCT_A), any(), anyInt(), any(), any(), any());
        verify(inventory, times(2)).stockIn(eq(PRODUCT_B), any(), anyInt(), any(), eq(receipt.inventoryKey(receipt.lines.get(1))), any());
    }

    @Test
    void order_with_an_unfinished_receipt_cannot_be_cancelled() {
        var order = approvedOrder();
        when(inventory.stockIn(any(), any(), anyInt(), any(), any(), any()))
                .thenReturn(new InventoryClient.Result(false, true, "Inventory rejected the stock-in (409)"));

        assertEquals("inventory_rejected", code(() -> service.receive(order.id, "k", "A-01", null, List.of(line(PRODUCT_A, 1)), "staff", TOKEN)));
        assertEquals("receipt_pending", code(() -> service.cancel(order.id)));
    }
}
