#!/bin/sh
# Создаёт bucket вложений в MinIO и делает его приватным.
# Повторный запуск безопасен: существующий bucket и политика не ломаются.

set -eu

ALIAS=local
ENDPOINT="${MINIO_ENDPOINT:-http://minio:9000}"
BUCKET="${MINIO_BUCKET:-attachments}"

mc alias set "$ALIAS" "$ENDPOINT" "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD" >/dev/null

mc mb --ignore-existing "$ALIAS/$BUCKET"
mc anonymous set none "$ALIAS/$BUCKET"

echo "Bucket $BUCKET готов: $ENDPOINT/$BUCKET"
