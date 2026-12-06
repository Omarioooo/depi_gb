package org.example;

import java.util.List;
import java.util.Optional;
import java.util.UUID;
import org.springframework.data.jpa.repository.JpaRepository;

public interface GoodsReceiptRepository extends JpaRepository<GoodsReceipt, UUID> {
    Optional<GoodsReceipt> findByOrderIdAndReceiptKey(UUID orderId, String receiptKey);

    List<GoodsReceipt> findByOrderIdOrderByReceivedAtDesc(UUID orderId);

    List<GoodsReceipt> findByOrderIdAndStatusNot(UUID orderId, GoodsReceipt.Status status);
}
