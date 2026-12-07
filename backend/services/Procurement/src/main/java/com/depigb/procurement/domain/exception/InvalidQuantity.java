package com.depigb.procurement.domain.exception;

/** Raised when an order line quantity is missing or not greater than zero. */
public class InvalidQuantity extends RuntimeException {

    public InvalidQuantity(String message) {
        super(message);
    }
}
