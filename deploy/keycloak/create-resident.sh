#!/bin/bash
# Создаёт жителя с ролью Resident.
#
# Жители не приходят из LDAP. Роль Resident даёт группа residents: она входит
# в defaultGroups, поэтому самозарегистрировавшийся пользователь получает роль сам.
# Скрипт нужен, чтобы создать жителя заранее (до первого входа) и гарантировать
# членство в группе и прямую роль — на случай, если группа ещё не создана.
#
# Использование: ./deploy/keycloak/create-resident.sh <username> <password> [email]

set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
ENV_FILE="${ROOT}/deploy/.env"
REALM="contractor"

USERNAME="${1:-}"
PASSWORD="${2:-}"
EMAIL="${3:-${USERNAME}@example.local}"

if [ -z "${USERNAME}" ] || [ -z "${PASSWORD}" ]; then
    echo "Использование: $0 <username> <password> [email]" >&2
    exit 1
fi

ADMIN_USER=$(grep -E '^KEYCLOAK_ADMIN_USERNAME=' "${ENV_FILE}" | cut -d= -f2- || true)
ADMIN_PASS=$(grep -E '^KEYCLOAK_ADMIN_PASSWORD=' "${ENV_FILE}" | cut -d= -f2- || true)
ADMIN_USER="${ADMIN_USER:-admin}"

TOKEN=$(curl -s -X POST "http://localhost:8080/realms/master/protocol/openid-connect/token" \
    -d 'grant_type=password' -d 'client_id=admin-cli' \
    -d "username=${ADMIN_USER}" --data-urlencode "password=${ADMIN_PASS}" \
    | python3 -c 'import json,sys; print(json.load(sys.stdin).get("access_token", ""))')

if [ -z "${TOKEN}" ]; then
    echo "Не удалось получить токен администратора Keycloak" >&2
    exit 1
fi

USER_ID=$(curl -s "http://localhost:8080/admin/realms/${REALM}/users?username=${USERNAME}&exact=true" \
    -H "Authorization: Bearer ${TOKEN}" \
    | python3 -c 'import json,sys; d=json.load(sys.stdin); print(d[0]["id"] if d else "")')

if [ -z "${USER_ID}" ]; then
    USER_ID=$(curl -s -D - -o /dev/null -X POST "http://localhost:8080/admin/realms/${REALM}/users" \
        -H "Authorization: Bearer ${TOKEN}" -H 'Content-Type: application/json' \
        -d "{\"username\":\"${USERNAME}\",\"email\":\"${EMAIL}\",\"firstName\":\"Житель\",\"lastName\":\"${USERNAME}\",\"enabled\":true,\"emailVerified\":true,\"requiredActions\":[]}" \
        | tr -d '\r' | sed -n 's/^[Ll]ocation: //p' | awk -F/ '{print $NF}')
    echo "create-resident: пользователь ${USERNAME} создан"
else
    echo "create-resident: пользователь ${USERNAME} уже есть"
fi

if [ -z "${USER_ID}" ]; then
    echo "Не удалось определить идентификатор пользователя ${USERNAME}" >&2
    exit 1
fi

# Имя и фамилия обязательны для входа: без них Keycloak отвечает «Account is not fully set up».
curl -s -o /dev/null -X PUT "http://localhost:8080/admin/realms/${REALM}/users/${USER_ID}" \
    -H "Authorization: Bearer ${TOKEN}" -H 'Content-Type: application/json' \
    -d "{\"email\":\"${EMAIL}\",\"firstName\":\"Житель\",\"lastName\":\"${USERNAME}\",\"enabled\":true,\"emailVerified\":true,\"requiredActions\":[]}"

curl -s -o /dev/null -X PUT "http://localhost:8080/admin/realms/${REALM}/users/${USER_ID}/reset-password" \
    -H "Authorization: Bearer ${TOKEN}" -H 'Content-Type: application/json' \
    -d "{\"type\":\"password\",\"value\":\"${PASSWORD}\",\"temporary\":false}"

ROLE_ID=$(curl -s "http://localhost:8080/admin/realms/${REALM}/roles/Resident" \
    -H "Authorization: Bearer ${TOKEN}" \
    | python3 -c 'import json,sys; print(json.load(sys.stdin).get("id", ""))')

HAS_ROLE=$(curl -s "http://localhost:8080/admin/realms/${REALM}/users/${USER_ID}/role-mappings/realm" \
    -H "Authorization: Bearer ${TOKEN}" \
    | python3 -c 'import json,sys; d=json.load(sys.stdin); print("yes" if any(r["name"]=="Resident" for r in d) else "no")')

GROUPS_JSON=$(curl -s "http://localhost:8080/admin/realms/${REALM}/groups"     -H "Authorization: Bearer ${TOKEN}")
RESIDENTS_GROUP_ID=$(python3 -c "import json,sys; d=json.loads(sys.argv[1]); print(next((g['id'] for g in d if g.get('name')==sys.argv[2]), ''))" "${GROUPS_JSON}" "residents")

if [ -n "${RESIDENTS_GROUP_ID}" ]; then
    IN_GROUP=$(curl -s "http://localhost:8080/admin/realms/${REALM}/users/${USER_ID}/groups"         -H "Authorization: Bearer ${TOKEN}"         | python3 -c "import json,sys; d=json.load(sys.stdin); print('yes' if any(g.get('id')==sys.argv[1] for g in d) else 'no')" "${RESIDENTS_GROUP_ID}")

    if [ "${IN_GROUP}" = "no" ]; then
        curl -s -o /dev/null -X PUT "http://localhost:8080/admin/realms/${REALM}/users/${USER_ID}/groups/${RESIDENTS_GROUP_ID}"             -H "Authorization: Bearer ${TOKEN}"
        echo "create-resident: ${USERNAME} добавлен в группу residents"
    fi
fi

if [ "${HAS_ROLE}" = "no" ]; then
    curl -s -o /dev/null -X POST "http://localhost:8080/admin/realms/${REALM}/users/${USER_ID}/role-mappings/realm" \
        -H "Authorization: Bearer ${TOKEN}" -H 'Content-Type: application/json' \
        -d "[{\"id\":\"${ROLE_ID}\",\"name\":\"Resident\"}]"
    echo "create-resident: ${USERNAME} получил роль Resident"
fi

echo "Готово: ${USERNAME} / пароль задан"
