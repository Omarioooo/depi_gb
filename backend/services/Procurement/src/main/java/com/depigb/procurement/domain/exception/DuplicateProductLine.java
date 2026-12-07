package com.depigb.procurement.domain.exception;

/** Raised when one order contains the same product more than once. */
public class DuplicateProductLine extends RuntimeException {

    public DuplicateProductLine() {
        super("A product may appear only once in a purchase order.");
    }
}
