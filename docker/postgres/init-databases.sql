-- Runs once on first start of the postgres container: one database per service.
CREATE DATABASE product_db;
CREATE DATABASE inventory_db;
CREATE DATABASE supplier_db;
CREATE DATABASE procurement_db;
CREATE DATABASE notification_db;
