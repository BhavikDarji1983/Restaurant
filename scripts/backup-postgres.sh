#!/usr/bin/env bash
set -euo pipefail

DB_HOST="${DB_HOST:-127.0.0.1}"
DB_PORT="${DB_PORT:-5432}"
DB_NAME="${POSTGRES_DB:-restaurant_ordering}"
DB_USER="${POSTGRES_USER:-postgres}"
OUTPUT_DIR="${OUTPUT_DIR:-backups}"

if [[ -z "${PGPASSWORD:-}" ]]; then
  echo "Error: PGPASSWORD must be set in environment." >&2
  exit 1
fi

mkdir -p "$OUTPUT_DIR"
STAMP="$(date -u +%Y%m%dT%H%M%SZ)"
BACKUP_FILE="${OUTPUT_DIR}/${DB_NAME}_${STAMP}.dump"

pg_dump -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -Fc -f "$BACKUP_FILE" "$DB_NAME"
sha256sum "$BACKUP_FILE" > "${BACKUP_FILE}.sha256"
echo "Backup created: $BACKUP_FILE"
