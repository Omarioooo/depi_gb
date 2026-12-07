package com.depigb.procurement.adapter.out.persistence;

import static org.assertj.core.api.Assertions.assertThat;

import com.depigb.procurement.application.model.PageResult;
import com.depigb.procurement.application.port.out.PurchaseOrderRepositoryPort;
import com.depigb.procurement.domain.model.PurchaseOrder;
import com.depigb.procurement.domain.model.PurchaseOrderLineDraft;
import com.depigb.procurement.domain.model.PurchaseOrderStatus;
import java.math.BigDecimal;
import java.time.Instant;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;
import java.util.stream.Stream;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.jdbc.core.JdbcTemplate;

@SpringBootTest
class PurchaseOrderRepositoryTest {

    private static final Instant NOW = Instant.parse("2026-11-27T10:00:00Z");
    private static final UUID PRODUCT_A = UUID.fromString("aaaaaaaa-1111-1111-1111-111111111111");
    private static final UUID PRODUCT_B = UUID.fromString("bbbbbbbb-1111-1111-1111-111111111111");

    @Autowired
    private JdbcTemplate jdbc;

    @Autowired
    private PurchaseOrderRepositoryPort orders;

    @BeforeEach
    void cleanTables() {
        jdbc.update("DELETE FROM event_publications");
        jdbc.update("DELETE FROM goods_receipts");
        jdbc.update("DELETE FROM purchase_order_lines");
        jdbc.update("DELETE FROM purchase_orders");
    }

    @Test
    void savesAndLoadsOrderWithAllLines() {
        PurchaseOrder draft = orders.save(draft(NOW));

        PurchaseOrder loaded = orders.findById(draft.id()).orElseThrow();

        assertThat(loaded.supplierId()).isEqualTo(draft.supplierId());
        assertThat(loaded.status()).isEqualTo(PurchaseOrderStatus.DRAFT);
        assertThat(loaded.lines()).hasSize(2);
        assertThat(loaded.lines())
                .extracting(line -> line.productId())
                .containsExactlyInAnyOrder(PRODUCT_A, PRODUCT_B);
        assertThat(loaded.lines())
                .allSatisfy(line -> assertThat(line.receivedQuantity())
                        .isEqualByComparingTo("0.000"));
    }

    @Test
    void findPageReturnsNewestFirstWithTotalElements() {
        PurchaseOrder oldest = orders.save(draft(NOW));
        PurchaseOrder middle = orders.save(draft(NOW.plusSeconds(1)));
        PurchaseOrder newest = orders.save(draft(NOW.plusSeconds(2)));

        PageResult<PurchaseOrder> firstPage = orders.findPage(0, 2);

        assertThat(firstPage.content())
                .extracting(PurchaseOrder::id)
                .containsExactly(newest.id(), middle.id());
        assertThat(firstPage.page()).isZero();
        assertThat(firstPage.size()).isEqualTo(2);
        assertThat(firstPage.totalElements()).isEqualTo(3);
        assertThat(firstPage.totalPages()).isEqualTo(2);

        PageResult<PurchaseOrder> secondPage = orders.findPage(1, 2);

        assertThat(secondPage.content())
                .extracting(PurchaseOrder::id)
                .containsExactly(oldest.id());
    }

    @Test
    void findPageBreaksCreatedAtTiesByIdAscending() {
        PurchaseOrder first = orders.save(draft(NOW));
        PurchaseOrder second = orders.save(draft(NOW));
        PurchaseOrder third = orders.save(draft(NOW));

        // PostgreSQL compares UUIDs as unsigned 128-bit values; the canonical
        // lowercase hex string order matches that comparison.
        List<UUID> expected = Stream.of(first.id(), second.id(), third.id())
                .sorted(Comparator.comparing(UUID::toString))
                .toList();

        assertThat(orders.findPage(0, 3).content())
                .extracting(PurchaseOrder::id)
                .containsExactlyElementsOf(expected);
    }

    @Test
    void updateReplacesSupplierAndLineSetAndKeepsExistingLineIdentity() {
        PurchaseOrder saved = orders.save(draft(NOW));
        UUID existingLineId = saved.lines().stream()
                .filter(line -> line.productId().equals(PRODUCT_A))
                .findFirst()
                .orElseThrow()
                .id();
        UUID newSupplier = UUID.randomUUID();

        PurchaseOrder updated = saved.replaceDetails(
                newSupplier,
                List.of(
                        new PurchaseOrderLineDraft(PRODUCT_A, new BigDecimal("12.000")),
                        new PurchaseOrderLineDraft(PRODUCT_B, new BigDecimal("3.000"))),
                NOW.plusSeconds(60));
        orders.save(updated);

        PurchaseOrder reloaded = orders.findById(saved.id()).orElseThrow();

        assertThat(reloaded.supplierId()).isEqualTo(newSupplier);
        assertThat(reloaded.updatedAt()).isEqualTo(NOW.plusSeconds(60));
        assertThat(reloaded.version()).isEqualTo(1);
        assertThat(reloaded.lines()).hasSize(2);
        assertThat(reloaded.lines().stream()
                        .filter(line -> line.productId().equals(PRODUCT_A))
                        .findFirst()
                        .orElseThrow()
                        .id())
                .isEqualTo(existingLineId);
        assertThat(reloaded.lines())
                .extracting(line -> line.orderedQuantity())
                .allSatisfy(quantity -> assertThat(quantity).isPositive());
    }

    @Test
    void updateRemovesLinesThatAreNoLongerRequested() {
        PurchaseOrder saved = orders.save(draft(NOW));

        PurchaseOrder updated = saved.replaceDetails(
                saved.supplierId(),
                List.of(new PurchaseOrderLineDraft(PRODUCT_A, new BigDecimal("10.000"))),
                NOW.plusSeconds(60));
        orders.save(updated);

        PurchaseOrder reloaded = orders.findById(saved.id()).orElseThrow();

        assertThat(reloaded.lines()).singleElement()
                .satisfies(line -> assertThat(line.productId()).isEqualTo(PRODUCT_A));
    }

    private PurchaseOrder draft(Instant createdAt) {
        return PurchaseOrder.create(
                UUID.randomUUID(),
                UUID.randomUUID(),
                "manager-1",
                List.of(
                        new PurchaseOrderLineDraft(PRODUCT_A, new BigDecimal("10.000")),
                        new PurchaseOrderLineDraft(PRODUCT_B, new BigDecimal("5.500"))),
                createdAt);
    }
}
