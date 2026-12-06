package org.example;

import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.dao.DataIntegrityViolationException;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.http.converter.HttpMessageNotReadableException;
import org.springframework.orm.ObjectOptimisticLockingFailureException;
import org.springframework.web.ErrorResponse;
import org.springframework.web.bind.annotation.ExceptionHandler;
import org.springframework.web.bind.annotation.RestControllerAdvice;
import org.springframework.web.method.annotation.MethodArgumentTypeMismatchException;

@RestControllerAdvice
public class ErrorHandler {
    public record ApiError(String code, String message) {}

    private static final Logger log = LoggerFactory.getLogger(ErrorHandler.class);

    @ExceptionHandler(ApiException.class)
    ResponseEntity<ApiError> api(ApiException e) {
        return ResponseEntity.status(e.status).body(new ApiError(e.code, e.getMessage()));
    }

    @ExceptionHandler({HttpMessageNotReadableException.class, MethodArgumentTypeMismatchException.class})
    ResponseEntity<ApiError> badInput(Exception e) {
        return ResponseEntity.badRequest().body(new ApiError("invalid_request", "The request body or a parameter is malformed."));
    }

    /** Two requests changed the same order at once; the loser can safely send its request again. */
    @ExceptionHandler({ObjectOptimisticLockingFailureException.class, DataIntegrityViolationException.class})
    ResponseEntity<ApiError> concurrent(Exception e) {
        return ResponseEntity.status(HttpStatus.CONFLICT)
                .body(new ApiError("concurrent_update", "The purchase order was changed by another request. Try again."));
    }

    @ExceptionHandler(Exception.class)
    ResponseEntity<ApiError> unexpected(Exception e) {
        // Spring's own errors (unknown route, wrong method, missing header) already carry the right status.
        if (e instanceof ErrorResponse spring)
            return ResponseEntity.status(spring.getStatusCode()).body(new ApiError("invalid_request", spring.getBody().getDetail()));
        log.error("Unhandled error", e);
        return ResponseEntity.internalServerError().body(new ApiError("internal_error", "An unexpected error occurred."));
    }
}
