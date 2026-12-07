package com.depigb.procurement.adapter.out.persistence;

import com.depigb.procurement.application.model.PageResult;
import com.depigb.procurement.application.port.out.PurchaseOrderRepositoryPort;
import com.depigb.procurement.domain.model.PurchaseOrder;
import java.util.Optional;
import java.util.UUID;
import org.springframework.data.domain.Page;
import org.springframework.data.domain.PageRequest;
import org.springframework.data.domain.Sort;
import org.springframework.stereotype.Repository;
import org.springframework.transaction.annotation.Transactional;

@Repository
public class PurchaseOrderPersistenceAdapter implements PurchaseOrderRepositoryPort {

    private static final Sort STABLE_ORDER =
            Sort.by(Sort.Order.desc("createdAt"), Sort.Order.asc("id"));

    private final PurchaseOrderJpaRepository repository;
    private final PurchaseOrderPersistenceMapper mapper;

    public PurchaseOrderPersistenceAdapter(
            PurchaseOrderJpaRepository repository, PurchaseOrderPersistenceMapper mapper) {
        this.repository = repository;
        this.mapper = mapper;
    }

    @Override
    @Transactional
    public PurchaseOrder save(PurchaseOrder order) {
        return mapper.toDomain(repository.saveAndFlush(mapper.toEntity(order)));
    }

    @Override
    @Transactional(readOnly = true)
    public Optional<PurchaseOrder> findById(UUID id) {
        return repository.findWithLinesById(id).map(mapper::toDomain);
    }

    @Override
    @Transactional(readOnly = true)
    public PageResult<PurchaseOrder> findPage(int page, int size) {
        Page<PurchaseOrderJpaEntity> result =
                repository.findAll(PageRequest.of(page, size, STABLE_ORDER));
        return new PageResult<>(
                result.getContent().stream().map(mapper::toDomain).toList(),
                page,
                size,
                result.getTotalElements());
    }
}
