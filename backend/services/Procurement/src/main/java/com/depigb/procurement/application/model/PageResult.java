package com.depigb.procurement.application.model;

import java.util.List;
import java.util.Objects;

/**
 * Page of results plus the metadata needed by the HTTP pagination envelope.
 *
 * @param content page items in the requested stable order
 * @param page zero-based page index
 * @param size requested page size
 * @param totalElements total matching rows across all pages
 */
public record PageResult<T>(
        List<T> content, int page, int size, long totalElements) {

    public PageResult {
        content = List.copyOf(Objects.requireNonNull(content, "content is required"));
        if (page < 0) {
            throw new IllegalArgumentException("page must not be negative");
        }
        if (size < 1) {
            throw new IllegalArgumentException("size must be positive");
        }
        if (totalElements < 0) {
            throw new IllegalArgumentException("totalElements must not be negative");
        }
    }

    public int totalPages() {
        return (int) ((totalElements + size - 1) / size);
    }
}
