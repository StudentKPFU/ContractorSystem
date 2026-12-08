#!/bin/bash
# Разрешает вход в админ-консоль Keycloak по http на локальном стенде.
#
# Зачем: Keycloak создаёт реалм master с sslRequired=EXTERNAL, поэтому админ-консоль
# и token endpoint отвечают «HTTPS required», хотя сервер запущен с --http-enabled=true.
# Наш реалм contractor импортируется с sslRequired=none, master импортом не управляется —
# его настройку приходится менять в базе Keycloak и перезапускать сервер.
#
# Когда запускать: после каждого пересоздания тома postgres-keycloak-data
# (docker compose ... down -v) или при первом подъёме стенда.
#
# Запуск из корня репозитория: ./deploy/keycloak/allow-http-master.sh

set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
ENV_FILE="${ROOT}/deploy/.env"
COMPOSE_FILE="${ROOT}/deploy/docker-compose.yml"

if [ ! -f "${ENV_FILE}" ]; then
    echo "Нет ${ENV_FILE}: скопируйте deploy/.env.example" >&2
    exit 1
fi

DB_USER=$(grep -E '^KEYCLOAK_DB_USER=' "${ENV_FILE}" | cut -d= -f2- || true)
DB_NAME=$(grep -E '^KEYCLOAK_DB_NAME=' "${ENV_FILE}" | cut -d= -f2- || true)
DB_USER="${DB_USER:-keycloak}"
DB_NAME="${DB_NAME:-keycloak}"

if ! docker ps --format '{{.Names}}' | grep -qx 'cs-postgres-keycloak'; then
    echo "Контейнер cs-postgres-keycloak не запущен: поднимите профиль auth." >&2
    exit 1
fi

echo "Реалм master: ssl_required = NONE (база ${DB_NAME}, пользователь ${DB_USER})"
docker exec cs-postgres-keycloak psql -U "${DB_USER}" -d "${DB_NAME}" \
    -c "update realm set ssl_required = 'NONE' where name = 'master'"

echo "Перезапуск Keycloak, чтобы он перечитал настройку реалма…"
docker compose -f "${COMPOSE_FILE}" --profile auth restart keycloak

echo "Готово. Админ-консоль: http://localhost:8080/admin/ (admin / KEYCLOAK_ADMIN_PASSWORD из deploy/.env)"
