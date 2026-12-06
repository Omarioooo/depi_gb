CREATE TABLE purchase_orders (
    id          uuid PRIMARY KEY,
    supplier_id uuid         NOT NULL,
    status      varchar(20)  NOT NULL,
    notes       varchar(1000),
    created_by  varchar(200),
    created_at  timestamptz  NOT NULL,
    updated_at  timestamptz  NOT NULL,
    approved_by varchar(200),
    approved_at timestamptz,
    version     bigint       NOT NULL
);
CREATE INDEX ix_purchase_orders_supplier_id ON purchase_orders (supplier_id);
CREATE INDEX ix_purchase_orders_status ON purchase_orders (status);
CREATE INDEX ix_purchase_orders_created_at ON purchase_orders (created_at);

CREATE TABLE purchase_order_lines (
    id                uuid PRIMARY KEY,
    order_id          uuid NOT NULL REFERENCES purchase_orders (id),
    line_no           int  NOT NULL,
    product_id        uuid NOT NULL,
    quantity_ordered  int  NOT NULL CHECK (quantity_ordered > 0),
    quantity_received int  NOT NULL CHECK (quantity_received >= 0 AND quantity_received <= quantity_ordered)
);
CREATE INDEX ix_purchase_order_lines_order_id ON purchase_order_lines (order_id);

CREATE TABLE goods_receipts (
    id          uuid PRIMARY KEY,
    order_id    uuid         NOT NULL REFERENCES purchase_orders (id),
    receipt_key varchar(100) NOT NULL,
    location    varchar(100) NOT NULL,
    reference   varchar(100),
    received_by varchar(200),
    received_at timestamptz  NOT NULL,
    status      varchar(20)  NOT NULL,
    last_error  varchar(1000),
    version     bigint       NOT NULL,
    CONSTRAINT ux_goods_receipts_order_key UNIQUE (order_id, receipt_key)
);

CREATE TABLE goods_receipt_lines (
    id            uuid PRIMARY KEY,
    receipt_id    uuid    NOT NULL REFERENCES goods_receipts (id),
    order_line_id uuid    NOT NULL REFERENCES purchase_order_lines (id),
    product_id    uuid    NOT NULL,
    quantity      int     NOT NULL CHECK (quantity > 0),
    applied       boolean NOT NULL
);
CREATE INDEX ix_goods_receipt_lines_receipt_id ON goods_receipt_lines (receipt_id);
