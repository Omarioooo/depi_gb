package com.depigb.procurement.adapter.out.persistence;

import java.util.Optional;
import java.util.UUID;
import org.springframework.data.jpa.repository.EntityGraph;
import org.springframework.data.jpa.repository.JpaRepository;

interface PurchaseOrderJpaRepository extends JpaRepository<PurchaseOrderJpaEntity, UUID> {

    @EntityGraph(attributePaths = "lines")
    Optional<PurchaseOrderJpaEntity> findWithLinesById(UUID id);
}
