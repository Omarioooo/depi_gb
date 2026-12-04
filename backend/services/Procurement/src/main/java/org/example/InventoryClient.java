package org.example;

import java.net.http.HttpClient;
import java.time.Duration;
import java.util.UUID;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.slf4j.MDC;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.http.HttpHeaders;
import org.springframework.http.MediaType;
import org.springframework.http.client.JdkClientHttpRequestFactory;
import org.springframework.stereotype.Component;
import org.springframework.web.client.HttpClientErrorException;
import org.springframework.web.client.RestClient;
import org.springframework.web.client.RestClientException;

/** Adds received goods to stock through Inventory's stock-in API (FR-PROC-10). */
@Component
public class InventoryClient {
    /** ok, or why not: rejected = Inventory refused it (4xx); otherwise Inventory could not be reached. */
    public record Result(boolean ok, boolean rejected, String error) {
        static final Result OK = new Result(true, false, null);
    }

    record StockIn(UUID productId, String location, int quantity, String reference, String reason) {}

    private static final Logger log = LoggerFactory.getLogger(InventoryClient.class);
    private final RestClient http;

    public InventoryClient(@Value("${services.inventory}") String baseUrl) {
        var factory = new JdkClientHttpRequestFactory(HttpClient.newBuilder().connectTimeout(Duration.ofSeconds(5)).build());
        factory.setReadTimeout(Duration.ofSeconds(10));
        http = RestClient.builder().baseUrl(baseUrl).requestFactory(factory).build();
    }

    /** authorization is the caller's own bearer token: Inventory checks it like any other request. */
    public Result stockIn(UUID productId, String location, int quantity, String reference, String idempotencyKey, String authorization) {
        try {
            http.post().uri("/api/inventory/stock-in")
                    .contentType(MediaType.APPLICATION_JSON)
                    .header("Idempotency-Key", idempotencyKey)
                    .headers(h -> {
                        if (authorization != null) h.set(HttpHeaders.AUTHORIZATION, authorization);
                        if (MDC.get(CorrelationFilter.MDC_KEY) != null) h.set(CorrelationFilter.HEADER, MDC.get(CorrelationFilter.MDC_KEY));
                    })
                    .body(new StockIn(productId, location, quantity, reference, "Purchase order receipt"))
                    .retrieve()
                    .toBodilessEntity();
            return Result.OK;
        } catch (HttpClientErrorException e) {
            log.warn("Inventory rejected stock-in for product {}: {} {}", productId, e.getStatusCode(), e.getResponseBodyAsString());
            return new Result(false, true, "Inventory rejected the stock-in (" + e.getStatusCode().value() + "): " + e.getResponseBodyAsString());
        } catch (RestClientException e) {
            log.warn("Inventory unavailable for stock-in of product {}", productId, e);
            return new Result(false, false, "Inventory service is unavailable.");
        }
    }
}
