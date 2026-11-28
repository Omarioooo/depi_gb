#!/usr/bin/env bash
# Write one compressed logical dump per application database.
#
# Database names come from the running PostgreSQL catalog, so this script has
# no separate database list to maintain. It is a manual utility; Docker Compose
# never runs it. Dumps are written under backups/<UTC timestamp>/ and are
# gitignored.
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT_DIR"

if ! docker compose exec -T postgres sh -c \
    'pg_isready -q -U "$POSTGRES_USER" -d postgres' >/dev/null 2>&1; then
    echo "PostgreSQL is not running. Start it with: docker compose up -d postgres" >&2
    exit 1
fi

readonly databases_sql="SELECT datname FROM pg_database WHERE datallowconn AND datname NOT IN ('postgres', 'template0', 'template1') AND datname NOT LIKE 'pg\_%' ORDER BY datname"

mapfile -t databases < <(
    docker compose exec -T postgres sh -c \
        'psql -U "$POSTGRES_USER" -d postgres -tAc "$1"' sh "$databases_sql" </dev/null
)

if [ "${#databases[@]}" -eq 0 ]; then
    echo "No application databases found in the PostgreSQL catalog." >&2
    exit 1
fi

for db in "${databases[@]}"; do
    case "$db" in
        ''|*[!a-z0-9_]*)
            echo "Refusing to back up unexpected database name '$db'." >&2
            exit 1
            ;;
    esac
done

stamp="$(date -u +%Y%m%dT%H%M%SZ)"
out="$ROOT_DIR/backups/$stamp"
mkdir -p "$out"

echo "Writing backups to $out"

for db in "${databases[@]}"; do
    tmp="$out/$db.dump.tmp"

    if ! docker compose exec -T postgres sh -c \
        'pg_dump -U "$POSTGRES_USER" -Fc --dbname="$1"' sh "$db" </dev/null > "$tmp"; then
        rm -f "$tmp"
        echo "Backup failed for database '$db'." >&2
        exit 1
    fi

    mv "$tmp" "$out/$db.dump"
    echo "Backed up $db"
done

echo "Backup complete: $out (${#databases[@]} database(s))"
