package com.depigb.procurement.domain.exception;

/** Raised when an edit targets an order that is no longer a Draft. */
public class OrderNotEditable extends RuntimeException {

    public OrderNotEditable() {
        super("Only draft orders can be edited.");
    }
}
