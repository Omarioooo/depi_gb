package com.depigb.procurement.domain.model;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatCode;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import com.depigb.procurement.domain.exception.AccessDenied;
import com.depigb.procurement.domain.exception.DuplicateProductLine;
import com.depigb.procurement.domain.exception.InvalidQuantity;
import com.depigb.procurement.domain.exception.OrderNotEditable;
import java.math.BigDecimal;
import java.time.Instant;
import java.util.List;
import java.util.UUID;
import org.junit.jupiter.api.Test;

class PurchaseOrderTest {

    private static final Instant NOW = Instant.parse("2026-11-27T10:00:00Z");
    private static final String CREATOR = "manager-1";
    private static final UUID SUPPLIER = UUID.randomUUID();
    private static final UUID PRODUCT_A = UUID.randomUUID();
    private static final UUID PRODUCT_B = UUID.randomUUID();

    @Test
    void createsDraftWithOneLinePerProductAndZeroReceivedQuantity() {
        UUID orderId = UUID.randomUUID();

        PurchaseOrder order = PurchaseOrder.create(
                orderId,
                SUPPLIER,
                CREATOR,
                List.of(line(PRODUCT_A, "10.000"), line(PRODUCT_B, "5.500")),
                NOW);

        assertThat(order.id()).isEqualTo(orderId);
        assertThat(order.status()).isEqualTo(PurchaseOrderStatus.DRAFT);
        assertThat(order.createdBy()).isEqualTo(CREATOR);
        assertThat(order.createdAt()).isEqualTo(NOW);
        assertThat(order.updatedAt()).isEqualTo(NOW);
        assertThat(order.version()).isZero();
        assertThat(order.lines()).hasSize(2);
        assertThat(order.lines())
                .allSatisfy(line -> {
                    assertThat(line.purchaseOrderId()).isEqualTo(orderId);
                    assertThat(line.receivedQuantity()).isEqualByComparingTo("0.000");
                    assertThat(line.id()).isNotNull();
                });
    }

    @Test
    void createRequiresSupplier() {
        assertThatThrownBy(() -> PurchaseOrder.create(
                        UUID.randomUUID(), null, CREATOR, List.of(line(PRODUCT_A, "1.000")), NOW))
                .isInstanceOf(NullPointerException.class)
                .hasMessageContaining("supplierId");
    }

    @Test
    void createRequiresAtLeastOneLine() {
        assertThatThrownBy(() -> PurchaseOrder.create(
                        UUID.randomUUID(), SUPPLIER, CREATOR, List.of(), NOW))
                .isInstanceOf(IllegalArgumentException.class)
                .hasMessage("at least one line is required");
    }

    @Test
    void createRejectsNonPositiveQuantities() {
        assertThatThrownBy(() -> PurchaseOrder.create(
                        UUID.randomUUID(),
                        SUPPLIER,
                        CREATOR,
                        List.of(line(PRODUCT_A, "0.000")),
                        NOW))
                .isInstanceOf(InvalidQuantity.class)
                .hasMessage("quantity must be greater than zero");

        assertThatThrownBy(() -> PurchaseOrder.create(
                        UUID.randomUUID(),
                        SUPPLIER,
                        CREATOR,
                        List.of(line(PRODUCT_A, "-1.000")),
                        NOW))
                .isInstanceOf(InvalidQuantity.class)
                .hasMessage("quantity must be greater than zero");
    }

    @Test
    void createRejectsDuplicateProducts() {
        assertThatThrownBy(() -> PurchaseOrder.create(
                        UUID.randomUUID(),
                        SUPPLIER,
                        CREATOR,
                        List.of(line(PRODUCT_A, "1.000"), line(PRODUCT_A, "2.000")),
                        NOW))
                .isInstanceOf(DuplicateProductLine.class);
    }

    @Test
    void replacesSupplierAndLineSetWhileKeepingExistingLineIdentity() {
        PurchaseOrder draft = draft();
        PurchaseOrderLine existing = draft.lines().getFirst();
        UUID newSupplier = UUID.randomUUID();

        PurchaseOrder updated = draft.replaceDetails(
                newSupplier,
                List.of(line(PRODUCT_A, "12.000"), line(PRODUCT_B, "3.000")),
                NOW.plusSeconds(60));

        assertThat(updated.supplierId()).isEqualTo(newSupplier);
        assertThat(updated.updatedAt()).isEqualTo(NOW.plusSeconds(60));
        assertThat(updated.lines()).hasSize(2);
        assertThat(updated.lines().getFirst().id()).isEqualTo(existing.id());
        assertThat(updated.lines().getFirst().orderedQuantity()).isEqualByComparingTo("12.000");
        assertThat(updated.lines().get(1).productId()).isEqualTo(PRODUCT_B);
    }

    @Test
    void replaceLinesRequiresAtLeastOneLine() {
        PurchaseOrder draft = draft();

        assertThatThrownBy(() -> draft.replaceLines(List.of(), NOW.plusSeconds(1)))
                .isInstanceOf(IllegalArgumentException.class)
                .hasMessage("at least one line is required");
    }

    @Test
    void addLineAppendsAndRejectsDuplicateProducts() {
        PurchaseOrder draft = draft();

        PurchaseOrder withSecondLine = draft.addLine(line(PRODUCT_B, "2.000"), NOW.plusSeconds(1));

        assertThat(withSecondLine.lines()).hasSize(2);
        assertThatThrownBy(() -> withSecondLine.addLine(line(PRODUCT_A, "1.000"), NOW))
                .isInstanceOf(DuplicateProductLine.class);
    }

    @Test
    void ownerCanEditOwnDraft() {
        PurchaseOrder draft = draft();

        assertThatCode(() -> draft.assertEditableBy(CREATOR, false)).doesNotThrowAnyException();
    }

    @Test
    void managerCanEditAnotherUsersDraft() {
        PurchaseOrder draft = draft();

        assertThatCode(() -> draft.assertEditableBy("someone-else", true))
                .doesNotThrowAnyException();
    }

    @Test
    void nonOwnerNonManagerCannotEditDraft() {
        PurchaseOrder draft = draft();

        assertThatThrownBy(() -> draft.assertEditableBy("someone-else", false))
                .isInstanceOf(AccessDenied.class);
    }

    @Test
    void onlyDraftIsEditable() {
        PurchaseOrder submitted = withStatus(draft(), PurchaseOrderStatus.SUBMITTED);

        assertThatThrownBy(submitted::assertEditable).isInstanceOf(OrderNotEditable.class);
        assertThatThrownBy(() -> submitted.assertEditableBy(CREATOR, true))
                .isInstanceOf(OrderNotEditable.class);
    }

    @Test
    void accessIsCheckedBeforeEditability() {
        PurchaseOrder submitted = withStatus(draft(), PurchaseOrderStatus.SUBMITTED);

        assertThatThrownBy(() -> submitted.assertEditableBy("someone-else", false))
                .isInstanceOf(AccessDenied.class);
    }

    private PurchaseOrder draft() {
        return PurchaseOrder.create(
                UUID.randomUUID(), SUPPLIER, CREATOR, List.of(line(PRODUCT_A, "10.000")), NOW);
    }

    private PurchaseOrder withStatus(PurchaseOrder order, PurchaseOrderStatus status) {
        return new PurchaseOrder(
                order.id(),
                order.supplierId(),
                status,
                order.createdBy(),
                order.createdAt(),
                order.updatedAt(),
                order.submittedAt(),
                order.approvedAt(),
                order.cancelledAt(),
                order.completedAt(),
                order.version(),
                order.lines());
    }

    private PurchaseOrderLineDraft line(UUID productId, String quantity) {
        return new PurchaseOrderLineDraft(productId, new BigDecimal(quantity));
    }
}
