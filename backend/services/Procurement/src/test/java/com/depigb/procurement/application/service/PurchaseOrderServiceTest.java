package com.depigb.procurement.application.service;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.Mockito.verify;
import static org.mockito.Mockito.when;

import com.depigb.procurement.application.model.Actor;
import com.depigb.procurement.application.model.PageResult;
import com.depigb.procurement.application.port.in.CreatePurchaseOrderCommand;
import com.depigb.procurement.application.port.in.UpdatePurchaseOrderCommand;
import com.depigb.procurement.application.port.out.PurchaseOrderRepositoryPort;
import com.depigb.procurement.domain.exception.AccessDenied;
import com.depigb.procurement.domain.exception.OrderNotEditable;
import com.depigb.procurement.domain.exception.OrderNotFound;
import com.depigb.procurement.domain.model.PurchaseOrder;
import com.depigb.procurement.domain.model.PurchaseOrderLine;
import com.depigb.procurement.domain.model.PurchaseOrderLineDraft;
import com.depigb.procurement.domain.model.PurchaseOrderStatus;
import java.math.BigDecimal;
import java.time.Instant;
import java.util.List;
import java.util.Optional;
import java.util.UUID;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.mockito.ArgumentCaptor;
import org.mockito.InjectMocks;
import org.mockito.Mock;
import org.mockito.junit.jupiter.MockitoExtension;

@ExtendWith(MockitoExtension.class)
class PurchaseOrderServiceTest {

    private static final String MANAGER_ID = "manager-1";
    private static final String OTHER_ID = "other-1";
    private static final Actor MANAGER = new Actor(MANAGER_ID, true);
    private static final Actor STAFF = new Actor(OTHER_ID, false);
    private static final UUID SUPPLIER = UUID.randomUUID();
    private static final UUID PRODUCT = UUID.randomUUID();
    private static final Instant NOW = Instant.parse("2026-11-27T10:00:00Z");

    @Mock
    private PurchaseOrderRepositoryPort orders;

    @InjectMocks
    private PurchaseOrderService service;

    @Test
    void createRequiresManagerRole() {
        CreatePurchaseOrderCommand command = createCommand();

        assertThatThrownBy(() -> service.create(command, STAFF))
                .isInstanceOf(AccessDenied.class);
    }

    @Test
    void createGeneratesUuidAndUsesTheActorAsCreator() {
        when(orders.save(any())).thenAnswer(invocation -> invocation.getArgument(0));

        PurchaseOrder created = service.create(createCommand(), MANAGER);

        assertThat(created.id()).isNotNull();
        assertThat(created.status()).isEqualTo(PurchaseOrderStatus.DRAFT);
        assertThat(created.createdBy()).isEqualTo(MANAGER_ID);
        assertThat(created.supplierId()).isEqualTo(SUPPLIER);
        assertThat(created.lines()).singleElement();
    }

    @Test
    void updateAppliesCreatorEdits() {
        PurchaseOrder existing = draft();
        when(orders.findById(existing.id())).thenReturn(Optional.of(existing));
        when(orders.save(any())).thenAnswer(invocation -> invocation.getArgument(0));

        PurchaseOrder updated = service.update(
                existing.id(),
                new UpdatePurchaseOrderCommand(
                        UUID.randomUUID(),
                        List.of(new PurchaseOrderLineDraft(PRODUCT, new BigDecimal("99.000")))),
                new Actor(MANAGER_ID, false));

        assertThat(updated.lines()).singleElement()
                .satisfies(line -> assertThat(line.orderedQuantity())
                        .isEqualByComparingTo("99.000"));
    }

    @Test
    void updateRejectsNonOwnerNonManager() {
        PurchaseOrder existing = draft();
        when(orders.findById(existing.id())).thenReturn(Optional.of(existing));

        assertThatThrownBy(() -> service.update(
                        existing.id(),
                        new UpdatePurchaseOrderCommand(SUPPLIER, existingLineDrafts()),
                        new Actor(OTHER_ID, false)))
                .isInstanceOf(AccessDenied.class);
    }

    @Test
    void updateAllowsManagerWhoIsNotTheCreator() {
        PurchaseOrder existing = draft();
        when(orders.findById(existing.id())).thenReturn(Optional.of(existing));
        when(orders.save(any())).thenAnswer(invocation -> invocation.getArgument(0));

        PurchaseOrder updated = service.update(
                existing.id(),
                new UpdatePurchaseOrderCommand(SUPPLIER, existingLineDrafts()),
                new Actor(OTHER_ID, true));

        ArgumentCaptor<PurchaseOrder> saved = ArgumentCaptor.forClass(PurchaseOrder.class);
        verify(orders).save(saved.capture());
        assertThat(saved.getValue().id()).isEqualTo(existing.id());
        assertThat(updated.id()).isEqualTo(existing.id());
    }

    @Test
    void updateRejectsNonDraftOrder() {
        UUID orderId = UUID.randomUUID();
        PurchaseOrder submitted = new PurchaseOrder(
                orderId,
                SUPPLIER,
                PurchaseOrderStatus.SUBMITTED,
                MANAGER_ID,
                NOW,
                NOW,
                NOW,
                null,
                null,
                null,
                0,
                List.of(new PurchaseOrderLine(
                        UUID.randomUUID(),
                        orderId,
                        PRODUCT,
                        new BigDecimal("10.000"),
                        BigDecimal.ZERO,
                        NOW,
                        NOW,
                        0)));
        when(orders.findById(orderId)).thenReturn(Optional.of(submitted));

        assertThatThrownBy(() -> service.update(
                        submitted.id(),
                        new UpdatePurchaseOrderCommand(SUPPLIER, existingLineDrafts()),
                        MANAGER))
                .isInstanceOf(OrderNotEditable.class);
    }

    @Test
    void updateMissingOrderThrowsNotFound() {
        UUID orderId = UUID.randomUUID();
        when(orders.findById(orderId)).thenReturn(Optional.empty());

        assertThatThrownBy(() -> service.update(
                        orderId, new UpdatePurchaseOrderCommand(SUPPLIER, existingLineDrafts()), MANAGER))
                .isInstanceOf(OrderNotFound.class);
    }

    @Test
    void getMissingOrderThrowsNotFound() {
        UUID orderId = UUID.randomUUID();
        when(orders.findById(orderId)).thenReturn(Optional.empty());

        assertThatThrownBy(() -> service.get(orderId)).isInstanceOf(OrderNotFound.class);
    }

    @Test
    void listRejectsPageSizeAboveMaximum() {
        assertThatThrownBy(() -> service.list(0, 101))
                .isInstanceOf(IllegalArgumentException.class);
    }

    @Test
    void listDelegatesAValidPageRequest() {
        when(orders.findPage(0, 100))
                .thenReturn(new PageResult<>(List.of(), 0, 100, 0));

        assertThat(service.list(0, 100).content()).isEmpty();
    }

    private CreatePurchaseOrderCommand createCommand() {
        return new CreatePurchaseOrderCommand(
                SUPPLIER,
                List.of(new PurchaseOrderLineDraft(PRODUCT, new BigDecimal("10.000"))));
    }

    private PurchaseOrder draft() {
        return PurchaseOrder.create(
                UUID.randomUUID(),
                SUPPLIER,
                MANAGER_ID,
                existingLineDrafts(),
                NOW);
    }

    private List<PurchaseOrderLineDraft> existingLineDrafts() {
        return List.of(new PurchaseOrderLineDraft(PRODUCT, new BigDecimal("10.000")));
    }
}
