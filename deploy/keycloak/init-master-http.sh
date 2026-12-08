#!/bin/bash
# Разрешает http для реалма master на локальном стенде.
#
# Зачем: Keycloak создаёт реалм master с sslRequired=EXTERNAL, поэтому админ-консоль
# и token endpoint отвечают «HTTPS required», хотя сервер запущен с --http-enabled=true.
# Реалм contractor импортируется из realm-export.json с sslRequired=none, а master
# импортом не управляется — его настройку нужно менять через Admin API.
#
# Почему это работает: EXTERNAL требует HTTPS только для внешних запросов, запросы
# с loopback разрешены. Контейнер делит сетевой namespace с Keycloak
# (network_mode: service:keycloak), поэтому kcadm ходит на 127.0.0.1 и проходит
# проверку даже до того, как настройка изменена. Дальше — обычный Admin API:
# кеш реалма инвалидируется сразу, перезапуск сервера не нужен.
#
# Скрипт идемпотентен: выполняется при каждом подъёме профиля auth.

set -uo pipefail

SERVER="http://127.0.0.1:8080"
USER_NAME="${KC_BOOTSTRAP_ADMIN_USERNAME:-admin}"
PASSWORD="${KC_BOOTSTRAP_ADMIN_PASSWORD:-}"
KCADM="/opt/keycloak/bin/kcadm.sh"
ATTEMPTS=60

if [ -z "${PASSWORD}" ]; then
    echo "keycloak-init: не задан KC_BOOTSTRAP_ADMIN_PASSWORD" >&2
    exit 1
fi

echo "keycloak-init: ждём Admin API на ${SERVER}…"
logged_in=false
for attempt in $(seq 1 "${ATTEMPTS}"); do
    if "${KCADM}" config credentials \
        --server "${SERVER}" \
        --realm master \
        --user "${USER_NAME}" \
        --password "${PASSWORD}" >/dev/null 2>&1; then
        logged_in=true
        break
    fi
    sleep 2
done

if [ "${logged_in}" != "true" ]; then
    echo "keycloak-init: Admin API не ответил за $((ATTEMPTS * 2)) секунд" >&2
    exit 1
fi

if "${KCADM}" update realms/master -s sslRequired=NONE; then
    echo "keycloak-init: реалм master переведён в sslRequired=NONE, админ-консоль доступна по http"
else
    echo "keycloak-init: не удалось изменить реалм master" >&2
    exit 1
fi
