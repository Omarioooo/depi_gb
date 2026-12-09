#!/bin/sh
# Runs once, on the first start of an empty PostgreSQL volume: one database per service plus Keycloak's own.
set -eu
for db in product_db inventory_db supplier_db procurement_db notification_db; do
  psql -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d postgres -c "CREATE DATABASE $db"
done
psql -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d postgres -c "CREATE ROLE keycloak_service LOGIN PASSWORD '$KEYCLOAK_DB_PASSWORD'"
psql -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d postgres -c "CREATE DATABASE keycloak_db OWNER keycloak_service"
