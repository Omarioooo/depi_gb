package com.depigb.procurement.domain.exception;

/** Raised when the caller may not perform the requested business operation. */
public class AccessDenied extends RuntimeException {

    public AccessDenied() {
        super("Access denied.");
    }
}
