package com.depigb.procurement.domain.exception;

/** Raised when a purchase order cannot be found. */
public class OrderNotFound extends RuntimeException {

    public OrderNotFound() {
        super("Purchase order not found.");
    }
}
