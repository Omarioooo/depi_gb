package com.depigb.procurement.application.model;

import java.util.Objects;

/**
 * Identity supplied by the trusted gateway, reduced to what use cases need.
 *
 * <p>The web adapter translates the request-scoped gateway context into this
 * type so the application layer does not depend on web or security types.</p>
 */
public record Actor(String userId, boolean manager) {

    public Actor {
        Objects.requireNonNull(userId, "userId is required");
        if (userId.isBlank()) {
            throw new IllegalArgumentException("userId must not be blank");
        }
    }
}
