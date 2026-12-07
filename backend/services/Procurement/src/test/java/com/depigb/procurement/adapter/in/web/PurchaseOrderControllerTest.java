package com.depigb.procurement.adapter.in.web;

import static org.assertj.core.api.Assertions.assertThat;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.ArgumentMatchers.eq;
import static org.mockito.Mockito.verify;
import static org.mockito.Mockito.verifyNoInteractions;
import static org.mockito.Mockito.when;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.put;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.header;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import com.depigb.procurement.adapter.in.web.security.GatewayHeaderFilter;
import com.depigb.procurement.application.model.Actor;
import com.depigb.procurement.application.model.PageResult;
import com.depigb.procurement.application.port.in.CreatePurchaseOrderUseCase;
import com.depigb.procurement.application.port.in.GetPurchaseOrderUseCase;
import com.depigb.procurement.application.port.in.ListPurchaseOrdersUseCase;
import com.depigb.procurement.application.port.in.UpdatePurchaseOrderUseCase;
import com.depigb.procurement.config.SecurityConfig;
import com.depigb.procurement.domain.exception.DuplicateProductLine;
import com.depigb.procurement.domain.exception.OrderNotEditable;
import com.depigb.procurement.domain.exception.OrderNotFound;
import com.depigb.procurement.domain.model.PurchaseOrder;
import com.depigb.procurement.domain.model.PurchaseOrderLineDraft;
import com.depigb.procurement.domain.model.PurchaseOrderStatus;
import java.math.BigDecimal;
import java.time.Instant;
import java.util.List;
import java.util.UUID;
import org.junit.jupiter.api.Test;
import org.mockito.ArgumentCaptor;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.autoconfigure.web.servlet.WebMvcTest;
import org.springframework.context.annotation.Import;
import org.springframework.http.MediaType;
import org.springframework.orm.ObjectOptimisticLockingFailureException;
import org.springframework.test.context.bean.override.mockito.MockitoBean;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.test.web.servlet.request.MockHttpServletRequestBuilder;

@WebMvcTest(PurchaseOrderController.class)
@Import({SecurityConfig.class, PurchaseOrderWebMapper.class})
class PurchaseOrderControllerTest {

    private static final String MANAGER_ID = "00000000-0000-0000-0000-000000000010";
    private static final String OTHER_USER_ID = "00000000-0000-0000-0000-000000000011";
    private static final UUID ORDER_ID = UUID.fromString("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static final UUID SUPPLIER_ID = UUID.fromString("11111111-1111-1111-1111-111111111111");
    private static final UUID PRODUCT_1 = UUID.fromString("22222222-2222-2222-2222-222222222222");
    private static final UUID PRODUCT_2 = UUID.fromString("33333333-3333-3333-3333-333333333333");
    private static final Instant NOW = Instant.parse("2026-11-27T10:00:00Z");

    @Autowired
    private MockMvc mockMvc;

    @MockitoBean
    private CreatePurchaseOrderUseCase createOrder;

    @MockitoBean
    private UpdatePurchaseOrderUseCase updateOrder;

    @MockitoBean
    private GetPurchaseOrderUseCase getOrder;

    @MockitoBean
    private ListPurchaseOrdersUseCase listOrders;

    @Test
    void managerCreatesDraftAndReceivesLocation() throws Exception {
        when(createOrder.create(any(), any())).thenReturn(draft());

        mockMvc.perform(asManager(post(PurchaseOrderController.BASE_PATH))
                        .contentType(MediaType.APPLICATION_JSON)
                        .content(createBody()))
                .andExpect(status().isCreated())
                .andExpect(header().string(
                        "Location", PurchaseOrderController.BASE_PATH + "/" + ORDER_ID))
                .andExpect(jsonPath("$.id").value(ORDER_ID.toString()))
                .andExpect(jsonPath("$.supplierId").value(SUPPLIER_ID.toString()))
                .andExpect(jsonPath("$.status").value("DRAFT"))
                .andExpect(jsonPath("$.createdBy").value(MANAGER_ID))
                .andExpect(jsonPath("$.lines.length()").value(2))
                .andExpect(jsonPath("$.lines[0].productId").value(PRODUCT_1.toString()))
                .andExpect(jsonPath("$.lines[0].orderedQuantity").value(10.000));

        ArgumentCaptor<Actor> actor = ArgumentCaptor.forClass(Actor.class);
        verify(createOrder).create(any(), actor.capture());
        assertThat(actor.getValue().userId()).isEqualTo(MANAGER_ID);
        assertThat(actor.getValue().manager()).isTrue();
    }

    @Test
    void staffCannotCreateDraft() throws Exception {
        mockMvc.perform(asStaff(post(PurchaseOrderController.BASE_PATH))
                        .contentType(MediaType.APPLICATION_JSON)
                        .content(createBody()))
                .andExpect(status().isForbidden())
                .andExpect(jsonPath("$.code").value("ACCESS_DENIED"));

        verifyNoInteractions(createOrder);
    }

    @Test
    void missingUserContextIsRejectedBeforeTheController() throws Exception {
        mockMvc.perform(post(PurchaseOrderController.BASE_PATH)
                        .contentType(MediaType.APPLICATION_JSON)
                        .content(createBody()))
                .andExpect(status().isForbidden())
                .andExpect(jsonPath("$.code").value("ACCESS_DENIED"));

        verifyNoInteractions(createOrder);
    }

    @Test
    void retrieveReturnsOrderWithLines() throws Exception {
        when(getOrder.get(ORDER_ID)).thenReturn(draft());

        mockMvc.perform(asManager(get(PurchaseOrderController.BASE_PATH + "/{id}", ORDER_ID)))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.id").value(ORDER_ID.toString()))
                .andExpect(jsonPath("$.status").value("DRAFT"))
                .andExpect(jsonPath("$.lines.length()").value(2));
    }

    @Test
    void missingOrderReturnsNotFound() throws Exception {
        when(getOrder.get(ORDER_ID)).thenThrow(new OrderNotFound());

        mockMvc.perform(asManager(get(PurchaseOrderController.BASE_PATH + "/{id}", ORDER_ID)))
                .andExpect(status().isNotFound())
                .andExpect(jsonPath("$.code").value("ORDER_NOT_FOUND"))
                .andExpect(jsonPath("$.detail").value("Purchase order not found."));
    }

    @Test
    void listIsPaginatedWithStableMetadata() throws Exception {
        when(listOrders.list(0, 20))
                .thenReturn(new PageResult<>(List.of(draft()), 0, 20, 1));

        mockMvc.perform(asManager(get(PurchaseOrderController.BASE_PATH)))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.page").value(0))
                .andExpect(jsonPath("$.size").value(20))
                .andExpect(jsonPath("$.totalElements").value(1))
                .andExpect(jsonPath("$.totalPages").value(1))
                .andExpect(jsonPath("$.content.length()").value(1))
                .andExpect(jsonPath("$.content[0].id").value(ORDER_ID.toString()));
    }

    @Test
    void listRejectsSizeAboveTheMaximum() throws Exception {
        mockMvc.perform(asManager(get(PurchaseOrderController.BASE_PATH)
                        .param("page", "0")
                        .param("size", "101")))
                .andExpect(status().isBadRequest())
                .andExpect(jsonPath("$.code").value("VALIDATION_FAILED"));

        verifyNoInteractions(listOrders);
    }

    @Test
    void creatorCanEditOwnDraft() throws Exception {
        PurchaseOrder edited = withStatus(draft(), PurchaseOrderStatus.DRAFT);
        when(updateOrder.update(eq(ORDER_ID), any(), any())).thenReturn(edited);

        mockMvc.perform(asManager(put(PurchaseOrderController.BASE_PATH + "/{id}", ORDER_ID))
                        .contentType(MediaType.APPLICATION_JSON)
                        .content(createBody()))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.id").value(ORDER_ID.toString()));

        ArgumentCaptor<Actor> actor = ArgumentCaptor.forClass(Actor.class);
        verify(updateOrder).update(eq(ORDER_ID), any(), actor.capture());
        assertThat(actor.getValue().userId()).isEqualTo(MANAGER_ID);
    }

    @Test
    void staffCannotEditDraft() throws Exception {
        mockMvc.perform(asStaff(put(PurchaseOrderController.BASE_PATH + "/{id}", ORDER_ID))
                        .contentType(MediaType.APPLICATION_JSON)
                        .content(createBody()))
                .andExpect(status().isForbidden())
                .andExpect(jsonPath("$.code").value("ACCESS_DENIED"));

        verifyNoInteractions(updateOrder);
    }

    @Test
    void editingNonDraftReturnsConflict() throws Exception {
        when(updateOrder.update(eq(ORDER_ID), any(), any()))
                .thenThrow(new OrderNotEditable());

        mockMvc.perform(asManager(put(PurchaseOrderController.BASE_PATH + "/{id}", ORDER_ID))
                        .contentType(MediaType.APPLICATION_JSON)
                        .content(createBody()))
                .andExpect(status().isConflict())
                .andExpect(jsonPath("$.code").value("ORDER_NOT_EDITABLE"));
    }

    @Test
    void concurrentUpdateReturnsConflict() throws Exception {
        when(updateOrder.update(eq(ORDER_ID), any(), any()))
                .thenThrow(new ObjectOptimisticLockingFailureException(
                        PurchaseOrder.class, ORDER_ID));

        mockMvc.perform(asManager(put(PurchaseOrderController.BASE_PATH + "/{id}", ORDER_ID))
                        .contentType(MediaType.APPLICATION_JSON)
                        .content(createBody()))
                .andExpect(status().isConflict())
                .andExpect(jsonPath("$.code").value("CONCURRENT_UPDATE"));
    }

    @Test
    void duplicateProductLineReturnsStableCode() throws Exception {
        when(createOrder.create(any(), any())).thenThrow(new DuplicateProductLine());

        mockMvc.perform(asManager(post(PurchaseOrderController.BASE_PATH))
                        .contentType(MediaType.APPLICATION_JSON)
                        .content(createBody()))
                .andExpect(status().isBadRequest())
                .andExpect(jsonPath("$.code").value("DUPLICATE_PRODUCT_LINE"));
    }

    @Test
    void invalidBodiesReturnFieldDetails() throws Exception {
        assertBadRequest("""
                {"supplierId":"%s","lines":[]}
                """.formatted(SUPPLIER_ID));
        assertBadRequest("""
                {"lines":[{"productId":"%s","quantity":1.000}]}
                """.formatted(PRODUCT_1));
        assertBadRequest("""
                {"supplierId":"%s","lines":[{"productId":"%s","quantity":0}]}
                """.formatted(SUPPLIER_ID, PRODUCT_1));
        assertBadRequest("""
                {"supplierId":"%s","lines":[{"productId":"%s","quantity":-1.000}]}
                """.formatted(SUPPLIER_ID, PRODUCT_1));
        assertBadRequest("""
                {"supplierId":"%s","lines":[{"quantity":1.000}]}
                """.formatted(SUPPLIER_ID));

        verifyNoInteractions(createOrder);
    }

    @Test
    void malformedOrderIdReturnsBadRequest() throws Exception {
        mockMvc.perform(asManager(get(PurchaseOrderController.BASE_PATH + "/not-a-uuid")))
                .andExpect(status().isBadRequest())
                .andExpect(jsonPath("$.code").value("VALIDATION_FAILED"));
    }

    private void assertBadRequest(String body) throws Exception {
        mockMvc.perform(asManager(post(PurchaseOrderController.BASE_PATH))
                        .contentType(MediaType.APPLICATION_JSON)
                        .content(body))
                .andExpect(status().isBadRequest())
                .andExpect(jsonPath("$.code").value("VALIDATION_FAILED"))
                .andExpect(jsonPath("$.errors").isArray());
    }

    private MockHttpServletRequestBuilder asManager(MockHttpServletRequestBuilder request) {
        return request.header(GatewayHeaderFilter.USER_ID_HEADER, MANAGER_ID)
                .header(GatewayHeaderFilter.USER_ROLES_HEADER, "MANAGER");
    }

    private MockHttpServletRequestBuilder asStaff(MockHttpServletRequestBuilder request) {
        return request.header(GatewayHeaderFilter.USER_ID_HEADER, OTHER_USER_ID)
                .header(GatewayHeaderFilter.USER_ROLES_HEADER, "STAFF");
    }

    private String createBody() {
        return """
                {
                  "supplierId": "%s",
                  "lines": [
                    { "productId": "%s", "quantity": 10.000 },
                    { "productId": "%s", "quantity": 5.500 }
                  ]
                }
                """.formatted(SUPPLIER_ID, PRODUCT_1, PRODUCT_2);
    }

    private PurchaseOrder draft() {
        return PurchaseOrder.create(
                ORDER_ID,
                SUPPLIER_ID,
                MANAGER_ID,
                List.of(
                        new PurchaseOrderLineDraft(PRODUCT_1, new BigDecimal("10.000")),
                        new PurchaseOrderLineDraft(PRODUCT_2, new BigDecimal("5.500"))),
                NOW);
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
}
