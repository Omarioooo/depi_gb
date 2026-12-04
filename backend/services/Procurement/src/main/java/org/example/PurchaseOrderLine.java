package org.example;

import jakarta.persistence.*;
import java.util.UUID;

@Entity
@Table(name = "purchase_order_lines")
public class PurchaseOrderLine {
    @Id
    public UUID id = UUID.randomUUID();
    public int lineNo;
    public UUID productId;
    public int quantityOrdered;
    public int quantityReceived;

    protected PurchaseOrderLine() {}

    PurchaseOrderLine(int lineNo, UUID productId, int quantityOrdered) {
        this.lineNo = lineNo;
        this.productId = productId;
        this.quantityOrdered = quantityOrdered;
    }
}
