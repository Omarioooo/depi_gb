package com.depigb.procurement.adapter.in.web.dto;

import java.util.List;

/**
 * Pagination envelope used by list endpoints.
 *
 * @param content page items
 * @param page zero-based page index
 * @param size requested page size
 * @param totalElements total matching rows
 * @param totalPages total number of pages
 */
public record PageResponse<T>(
        List<T> content,
        int page,
        int size,
        long totalElements,
        int totalPages) {
}
