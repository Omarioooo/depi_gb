package org.example;

import jakarta.persistence.*;
import java.util.UUID;

@Entity
@Table(name = "goods_receipt_lines")
public class GoodsReceiptLine {
    @Id
    public UUID id = UUID.randomUUID();
    public UUID orderLineId;
    public UUID productId;
    public int quantity;
    /** True once Inventory confirmed this line's stock-in. */
    public boolean applied;

    protected GoodsReceiptLine() {}

    GoodsReceiptLine(UUID orderLineId, UUID productId, int quantity) {
        this.orderLineId = orderLineId;
        this.productId = productId;
        this.quantity = quantity;
    }
}
