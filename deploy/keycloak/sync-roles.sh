#!/bin/bash
# Приводит realm-роли сотрудников в соответствие с LDAP-атрибутом title.
#
# Зачем: роли в токене берутся из realm-ролей Keycloak (claim roles заполняет
# realm-role mapper). LDAP остаётся источником истины по роли сотрудника: маппер
# userRole ← title кладёт должность в атрибут пользователя, а этот скрипт выдаёт
# соответствующую realm-роль. Resident больше не входит в default-roles-contractor,
# поэтому жителями становятся только те, кому роль выдали явно.
#
# Когда запускать: после подъёма профиля auth и после изменения сотрудников в LDAP.
# Идемпотентен: повторный запуск ничего не дублирует.

set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
ENV_FILE="${ROOT}/deploy/.env"
REALM="contractor"

if [ ! -f "${ENV_FILE}" ]; then
    echo "Нет ${ENV_FILE}: скопируйте deploy/.env.example" >&2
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

ROLE_JSON=$(curl -s "http://localhost:8080/admin/realms/${REALM}/roles" -H "Authorization: Bearer ${TOKEN}")
GROUPS_JSON=$(curl -s "http://localhost:8080/admin/realms/${REALM}/groups" -H "Authorization: Bearer ${TOKEN}")
RESIDENTS_GROUP_ID=$(python3 -c "import json,sys; d=json.loads(sys.argv[1]); print(next((g['id'] for g in d if g.get('name')==sys.argv[2]), ''))" "${GROUPS_JSON}" "residents")
USERS_JSON=$(curl -s "http://localhost:8080/admin/realms/${REALM}/users?briefRepresentation=false&max=500" \
    -H "Authorization: Bearer ${TOKEN}")

plan=$(python3 - "${ROLE_JSON}" "${USERS_JSON}" <<'PY'
import json
import sys

roles = {role['name']: role['id'] for role in json.loads(sys.argv[1])}
users = json.loads(sys.argv[2])

for user in users:
    attributes = user.get('attributes') or {}
    desired = (attributes.get('userRole') or [None])[0]

    if not desired:
        continue

    if desired not in roles:
        print(f"warning\t{user['username']}\t{desired}\tнет такой realm-роли")
        continue

    print(f"mapping\t{user['id']}\t{user['username']}\t{desired}")
PY
)

if [ -z "${plan}" ]; then
    echo "sync-roles: сотрудников с атрибутом userRole нет"
    exit 0
fi

mapped=0
while IFS=$'\t' read -r action user_id username role; do
    [ -z "${action}" ] && continue

    if [ "${action}" = "warning" ]; then
        echo "sync-roles: пропуск ${username} — ${role}" >&2
        continue
    fi

    role_id=$(python3 -c "import json,sys; d=json.loads(sys.argv[1]); print(next((r['id'] for r in d if r['name']==sys.argv[2]), ''))" "${ROLE_JSON}" "${role}")
    if [ -z "${role_id}" ]; then
        echo "sync-roles: роль ${role} не найдена" >&2
        continue
    fi

    current=$(curl -s "http://localhost:8080/admin/realms/${REALM}/users/${user_id}/role-mappings/realm" \
        -H "Authorization: Bearer ${TOKEN}")
    has_role=$(python3 -c "import json,sys; d=json.loads(sys.argv[1]); print('yes' if any(r['name']==sys.argv[2] for r in d) else 'no')" "${current}" "${role}")

    if [ "${has_role}" = "no" ]; then
        curl -s -o /dev/null -X POST "http://localhost:8080/admin/realms/${REALM}/users/${user_id}/role-mappings/realm" \
            -H "Authorization: Bearer ${TOKEN}" -H 'Content-Type: application/json' \
            -d "[{\"id\":\"${role_id}\",\"name\":\"${role}\"}]"
        echo "sync-roles: ${username} -> ${role}"
        mapped=$((mapped + 1))
    fi

    # Resident не должен оставаться у сотрудника: он выдаётся только жителям явно.
    resident_id=$(python3 -c "import json,sys; d=json.loads(sys.argv[1]); print(next((r['id'] for r in d if r['name']==sys.argv[2]), ''))" "${current}" "Resident")
    if [ -n "${resident_id}" ] && [ "${role}" != "Resident" ]; then
        curl -s -o /dev/null -X DELETE "http://localhost:8080/admin/realms/${REALM}/users/${user_id}/role-mappings/realm" \
            -H "Authorization: Bearer ${TOKEN}" -H 'Content-Type: application/json' \
            -d "[{\"id\":\"${resident_id}\",\"name\":\"Resident\"}]"
        echo "sync-roles: ${username} — роль Resident снята"
    fi

    # Житель определяется членством в группе residents (она выдаётся по умолчанию при регистрации).
    # Сотрудник в этой группе оставаться не должен.
    if [ -n "${RESIDENTS_GROUP_ID}" ] && [ "${role}" != "Resident" ]; then
        user_groups=$(curl -s "http://localhost:8080/admin/realms/${REALM}/users/${user_id}/groups"             -H "Authorization: Bearer ${TOKEN}")
        in_group=$(python3 -c "import json,sys; d=json.loads(sys.argv[1]); print('yes' if any(g.get('id')==sys.argv[2] for g in d) else 'no')" "${user_groups}" "${RESIDENTS_GROUP_ID}")

        if [ "${in_group}" = "yes" ]; then
            curl -s -o /dev/null -X DELETE "http://localhost:8080/admin/realms/${REALM}/users/${user_id}/groups/${RESIDENTS_GROUP_ID}"                 -H "Authorization: Bearer ${TOKEN}"
            echo "sync-roles: ${username} — членство в группе residents снято"
        fi
    fi
done <<< "${plan}"

echo "sync-roles: выдано ролей — ${mapped}"
