#!/bin/bash
# Загружает тестовых сотрудников в OpenLDAP (профиль auth).
#
# Разовый контейнер ldap-seed: запускается после openldap, дожидается каталога,
# добавляет записи идемпотентно (пропускает уже существующие dn) и завершается.
# Плейсхолдер {{ LDAP_BASE_DN }} в seed LDIF заменяется базой каталога.

set -uo pipefail

BASE_DN="dc=contractor,dc=local"
ADMIN_DN="cn=admin,${BASE_DN}"
SEED="/seed/50-users.ldif"
LOG="/tmp/ldapadd.log"

# depends_on(service_healthy) проверяет состояние openldap в момент старта,
# но после рестартов каталог может быть ещё не готов. search base отвечает
# кодом 32 (No such object) и тогда, когда база ещё не создана — поэтому
# ждём прямой Bind администратора: он работает только на поднятом slapd.
# root DSE при этом пуст, DN администратора в него не входит, поэтому bind
# выполняется без предварительного поиска.
ready=false
for _ in $(seq 1 30); do
    if ldapwhoami -x -H ldap://openldap:389 -D "$ADMIN_DN" -w "$LDAP_ADMIN_PASSWORD" >/dev/null 2>&1; then
        ready=true
        break
    fi
    sleep 2
done

if [ "$ready" != "true" ]; then
    echo "ldap-seed: каталог openldap недоступен или пароль администратора неверен" >&2
    exit 1
fi

sed "s/{{ LDAP_BASE_DN }}/$BASE_DN/g" "$SEED" |
    ldapadd -c -x -H ldap://openldap:389 -D "$ADMIN_DN" -w "$LDAP_ADMIN_PASSWORD" >"$LOG" 2>&1 || true

added=$(grep -c '^adding new entry' "$LOG" || true)
exists=$(grep -cE 'Already exists|Attribute or value exists|ldap_add: (20|68)' "$LOG" || true)
failed=$(grep -E 'ldap_add:' "$LOG" | grep -vcE 'Already exists|Attribute or value exists|ldap_add: (20|68)' || true)

echo "ldap-seed: добавлено ${added:-0}, уже было ${exists:-0}, ошибок ${failed:-0}."

if [ "${failed:-0}" -gt 0 ]; then
    grep -E 'ldap_add:' "$LOG" | grep -vE 'Already exists|Attribute or value exists|ldap_add: (20|68)' >&2
    exit 1
fi

# Фаза 2 (ADR-016): прописываем сотрудникам departmentNumber = entryUUID их организации.
# entryUUID генерирует slapd при добавлении записи, поэтому узнать его можно только
# после импорта: читаем организации из каталога и модифицируем записи сотрудников.
# Keycloak кладёт departmentNumber в токен как organizationId.
for org in ald water heat electric roads garbage; do
    uuid=$(ldapsearch -x -H ldap://openldap:389 -D "$ADMIN_DN" -w "$LDAP_ADMIN_PASSWORD" \
        -b "ou=${org},ou=organizations,${BASE_DN}" -s base entryUUID 2>/dev/null \
        | grep '^entryUUID:' | head -1 | awk '{print $2}')
    if [ -z "$uuid" ]; then
        echo "ldap-seed: организация ${org} не найдена, departmentNumber не выставлен" >&2
        continue
    fi
    ldapsearch -x -H ldap://openldap:389 -D "$ADMIN_DN" -w "$LDAP_ADMIN_PASSWORD" \
        -b "ou=employees,${BASE_DN}" "(&(objectClass=inetOrgPerson)(employeeNumber=${org}))" dn 2>/dev/null \
        | grep '^dn:' | awk '{print $2}' | while read -r dn; do
        printf 'dn: %s\nchangetype: modify\nreplace: departmentNumber\ndepartmentNumber: %s\n\n' "$dn" "$uuid" |
            ldapmodify -x -H ldap://openldap:389 -D "$ADMIN_DN" -w "$LDAP_ADMIN_PASSWORD" >/dev/null 2>&1
    done
    echo "ldap-seed: организация ${org} -> departmentNumber ${uuid}"
done
