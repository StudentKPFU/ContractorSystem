#!/usr/bin/env python3
"""Seed NSI: статические справочники + проекция OpenLDAP, затем публикация версий.

Скрипт идемпотентен: все строки пишутся через upsert по стабильным ключам, а идентификаторы
сотрудников и организаций берутся из entryUUID каталога, чтобы NSI и Keycloak совпадали
(ADR-016). Запускается с хоста: SQL применяется через psql внутри контейнера cs-postgres-nsi,
LDAP читается через ldapsearch внутри cs-openldap.

Использование:
    ./deploy/nsi/seed.py            # залить данные и опубликовать версии
    ./deploy/nsi/seed.py --no-publish
"""

import base64
import json
import os
import subprocess
import sys
import urllib.error
import urllib.parse
import urllib.request
import uuid

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ENV_FILE = os.path.join(ROOT, 'deploy', '.env')
LDAP_BASE = 'dc=contractor,dc=local'
NAMESPACE = uuid.UUID('2f8e3f0e-3b5f-4d0f-9a2f-6b7c8d9e0f11')
NSI_URL = 'http://localhost:5235'
SCOPES = ['Cities', 'Organizations', 'Categories', 'Facilities', 'Employees', 'Teams', 'SLARules']


def load_env():
    env = {}
    with open(ENV_FILE) as handle:
        for line in handle:
            line = line.strip()
            if line and not line.startswith('#') and '=' in line:
                key, value = line.split('=', 1)
                env[key.strip()] = value.strip()
    return env


def uid(name):
    return str(uuid.uuid5(NAMESPACE, name))


def sql_text(value):
    return "'" + value.replace("'", "''") + "'"


def run(command, stdin=None):
    result = subprocess.run(command, input=stdin, text=True, capture_output=True)
    if result.returncode != 0:
        raise SystemExit(' '.join(command) + ' -> код ' + str(result.returncode) + ':\n' + result.stderr)
    return result


def psql(sql):
    run(['docker', 'exec', '-i', 'cs-postgres-nsi', 'psql', '-U', 'nsi_service', '-d', 'nsi_db',
         '-v', 'ON_ERROR_STOP=1', '-q', '-t'], stdin=sql)


def ldap_entries(env, base, attributes):
    result = run(['docker', 'exec', 'cs-openldap', 'ldapsearch', '-x', '-H', 'ldap://localhost',
                  '-D', 'cn=admin,' + LDAP_BASE, '-w', env['LDAP_ADMIN_PASSWORD'],
                  '-b', base, '(objectClass=*)', '-LLL'] + attributes).stdout
    entries = []
    current = None
    for line in result.splitlines():
        if line.startswith('dn: '):
            current = {'dn': line[4:]}
            entries.append(current)
        elif ':: ' in line and current is not None:
            key, value = line.split(':: ', 1)
            current.setdefault(key, []).append(base64.b64decode(value).decode('utf-8'))
        elif ': ' in line and current is not None:
            key, value = line.split(': ', 1)
            current.setdefault(key, []).append(value)
    return [entry for entry in entries if entry.get('entryUUID')]


def build_sql(env):
    organizations = ldap_entries(env, 'ou=organizations,' + LDAP_BASE, ['entryUUID', 'ou', 'o'])
    employees = ldap_entries(env, 'ou=employees,' + LDAP_BASE, ['entryUUID', 'uid', 'cn', 'title', 'departmentNumber'])

    city_id = uid('city:PERM')
    streets = {
        'Ленина': uid('street:PERM:Ленина'),
        'Мира': uid('street:PERM:Мира'),
    }

    org_ids = {}
    org_rows = []
    for entry in organizations:
        code = entry.get('ou', [''])[0]
        name = entry.get('o', [''])[0]
        if code in ('', 'organizations', 'employees'):
            continue
        org_id = entry['entryUUID'][0]
        org_ids[code] = org_id
        org_type = 'ManagementCompany' if code == 'ald' else 'ResourceSupplier'
        legal = 'ООО «АЛД»' if code == 'ald' else 'МУП «Водоканал»'
        org_rows.append(
            'INSERT INTO organization (id, code, city_id, organization_type_code, legal_name, status,'
            ' is_independent_crew, valid_from) VALUES ('
            f"{sql_text(org_id)}, {sql_text(code)}, {sql_text(city_id)}, {sql_text(org_type)},"
            f" {sql_text(legal)}, 'Active', false, now()) ON CONFLICT (id) DO UPDATE SET"
            ' code = EXCLUDED.code, organization_type_code = EXCLUDED.organization_type_code,'
            ' legal_name = EXCLUDED.legal_name;')

    facilities = [
        ('дом-ленина-1', 'Дом на Ленина, 1', 'ApartmentBuilding', 'Ленина', '1', 58.0105, 56.2502),
        ('дом-ленина-3', 'Дом на Ленина, 3', 'ApartmentBuilding', 'Ленина', '3', 58.0112, 56.2509),
        ('дом-мира-5', 'Дом на Мира, 5', 'ApartmentBuilding', 'Мира', '5', 58.0098, 56.2495),
        ('труба-ленина', 'Труба на Ленина', 'WaterPipe', 'Ленина', '1', 58.0101, 56.2490),
    ]

    facility_rows = []
    address_rows = []
    responsibility_rows = []
    for slug, name, kind, street, house, latitude, longitude in facilities:
        facility_id = uid('facility:' + slug)
        facility_rows.append(
            'INSERT INTO facility (id, city_id, asset_kind_code, name, street_id, location_text, location,'
            ' is_active, updated_at) VALUES ('
            f"{sql_text(facility_id)}, {sql_text(city_id)}, {sql_text(kind)}, {sql_text(name)},"
            f" {sql_text(streets[street])}, {sql_text('г. Пермь, ' + street + ', ' + house)},"
            f" ST_SetSRID(ST_MakePoint({longitude}, {latitude}), 4326), true, now())"
            ' ON CONFLICT (id) DO UPDATE SET location = EXCLUDED.location, name = EXCLUDED.name;')
        address_rows.append(
            'INSERT INTO facility_address (id, facility_id, street, house, is_primary) VALUES ('
            f"{sql_text(uid('address:' + slug))}, {sql_text(facility_id)}, {sql_text(street)},"
            f" {sql_text(house)}, true) ON CONFLICT (id) DO UPDATE SET street = EXCLUDED.street;")

        if kind == 'WaterPipe':
            responsibility_rows.append((facility_id, 'WATER', 'water'))
        else:
            responsibility_rows.append((facility_id, 'WATER', 'ald'))
            responsibility_rows.append((facility_id, 'HEAT', 'ald'))

    responsibility_sql = []
    for facility_id, category, org_code in responsibility_rows:
        responsibility_sql.append(
            'INSERT INTO facility_responsibility (id, facility_id, category_code, organization_id,'
            ' priority, valid_from, assigned_by, created_at) VALUES ('
            f"{sql_text(uid(f'responsibility:{facility_id}:{category}'))}, {sql_text(facility_id)},"
            f" {sql_text(category)}, {sql_text(org_ids[org_code]) if org_code in org_ids else sql_text(uid('org:' + org_code))},"
            " 0, now(), 'seed', now()) ON CONFLICT (id) DO UPDATE SET"
            ' organization_id = EXCLUDED.organization_id;')

    team_sql = []
    member_sql = []
    employee_rows = []
    lead_worker_uids = {'ald-worker-02'}
    by_uid = {}
    for entry in employees:
        employee_uid = entry.get('uid', [''])[0]
        by_uid[employee_uid] = entry['entryUUID'][0]

    for entry in employees:
        employee_uid = entry.get('uid', [''])[0]
        title = entry.get('title', ['Other'])[0]
        department = entry.get('departmentNumber', [''])[0]
        if not department:
            # Сотрудники без организации в каталоге (например, администрация города) в NSI не проецируются.
            continue
        role = title if title in ('Dispatcher', 'Worker', 'Foreman') else 'Other'
        can_be_lead = role in ('Foreman', 'Dispatcher') or employee_uid in lead_worker_uids
        employee_rows.append(
            'INSERT INTO employee (id, organization_id, display_name, role, can_be_lead, status,'
            ' valid_from, updated_at) VALUES ('
            f"{sql_text(entry['entryUUID'][0])},"
            f" {sql_text(department or uid('org:ald'))},"
            f" {sql_text(entry.get('cn', [employee_uid])[0])}, {sql_text(role)},"
            f" {'true' if can_be_lead else 'false'}, 'Active', now(), now())"
            ' ON CONFLICT (id) DO UPDATE SET organization_id = EXCLUDED.organization_id,'
            ' role = EXCLUDED.role, display_name = EXCLUDED.display_name,'
            ' can_be_lead = EXCLUDED.can_be_lead;')

    teams = [
        ('ald-1', 'ald', 'Бригада АЛД №1', by_uid.get('ald-foreman-01'),
         [by_uid.get('ald-foreman-01'), by_uid.get('ald-worker-01')]),
        ('water-1', 'water', 'Бригада Водоканала №1', None, [by_uid.get('water-worker-01')]),
        ('ald-2', 'ald', 'Бригада АЛД №2', by_uid.get('ald-foreman-02'),
         [by_uid.get('ald-foreman-02'), by_uid.get('ald-worker-02'), by_uid.get('ald-worker-03'),
          by_uid.get('ald-worker-04'), by_uid.get('ald-worker-05'), by_uid.get('ald-worker-06')]),
        ('water-2', 'water', 'Бригада Водоканала №2', by_uid.get('water-foreman-02'),
         [by_uid.get('water-foreman-02'), by_uid.get('water-worker-02'), by_uid.get('water-worker-03'),
          by_uid.get('water-worker-04'), by_uid.get('water-worker-05')]),
    ]
    for slug, org_code, name, foreman, members in teams:
        members = [member for member in members if member]
        team_id = uid('team:' + slug)
        team_sql.append(
            'INSERT INTO contractor_team_ref (id, organization_id, name, kind, foreman_user_id,'
            ' member_count, is_active) VALUES ('
            f"{sql_text(team_id)}, {sql_text(org_ids[org_code]) if org_code in org_ids else sql_text(uid('org:' + org_code))},"
            f" {sql_text(name)}, 'Crew',"
            f" {sql_text(foreman) if foreman else 'NULL'}, {len(members)}, true)"
            ' ON CONFLICT (id) DO UPDATE SET member_count = EXCLUDED.member_count;')
        for member in members:
            member_role = 'Foreman' if member == foreman else 'Worker'
            member_sql.append(
                'INSERT INTO team_member (team_id, employee_id, role_in_team, is_active, joined_at)'
                f" VALUES ({sql_text(team_id)}, {sql_text(member)}, {sql_text(member_role)}, true, now())"
                ' ON CONFLICT (team_id, employee_id) DO NOTHING;')

    static_sql = [
        'INSERT INTO city (id, code, name, timezone, is_active) VALUES ('
        f"{sql_text(city_id)}, 'PERM', 'Пермь', 'Asia/Yekaterinburg', true)"
        ' ON CONFLICT (id) DO UPDATE SET name = EXCLUDED.name;',
        "INSERT INTO organization_type (code, name, can_own_coverage, can_receive_from_dispatch, is_active) VALUES"
        " ('ManagementCompany', 'Управляющая компания', true, true, true),"
        " ('ResourceSupplier', 'Ресурсоснабжающая организация', true, true, true),"
        " ('CityDepartment', 'Городское подразделение', true, false, true)"
        ' ON CONFLICT (code) DO UPDATE SET name = EXCLUDED.name;',
        "INSERT INTO incident_category (id, code, parent_code, name, default_priority,"
        " duplicate_window_hours, duplicate_radius_meters, is_active) VALUES"
        f" ({sql_text(uid('category:WATER'))}, 'WATER', NULL, 'Авария водоснабжения', 'Normal', 24, 150, true),"
        f" ({sql_text(uid('category:HEAT'))}, 'HEAT', NULL, 'Проблема с отоплением', 'Normal', 24, 150, true),"
        f" ({sql_text(uid('category:ELECTRICITY'))}, 'ELECTRICITY', NULL, 'Проблема с электричеством', 'Normal', 24, 150, true),"
        f" ({sql_text(uid('category:ROADS'))}, 'ROADS', NULL, 'Дорожное покрытие', 'Low', 48, 200, true),"
        f" ({sql_text(uid('category:GARBAGE'))}, 'GARBAGE', NULL, 'Навал мусора', 'Low', 72, 300, true)"
        ' ON CONFLICT (id) DO UPDATE SET name = EXCLUDED.name;',
        "INSERT INTO asset_kind (code, name, geometry_kind, category_group, has_floors, has_length, is_active) VALUES"
        " ('ApartmentBuilding', 'Жилой дом', 'Point', 'ЖКХ', true, false, true),"
        " ('WaterPipe', 'Труба водоснабжения', 'LineString', 'Водоснабжение', false, true, true),"
        " ('Road', 'Участок дороги', 'LineString', 'Дороги', false, true, true)"
        ' ON CONFLICT (code) DO UPDATE SET name = EXCLUDED.name;',
    ]
    for street, street_id in streets.items():
        static_sql.append(
            'INSERT INTO street (id, city_id, name, name_full, is_active) VALUES ('
            f"{sql_text(street_id)}, {sql_text(city_id)}, {sql_text(street)}, {sql_text('улица ' + street)}, true)"
            ' ON CONFLICT (id) DO UPDATE SET name = EXCLUDED.name;')

    sla_sql = []
    sla_settings = [
        ('WATER', 'Normal', 60, 480), ('WATER', 'Critical', 30, 240),
        ('HEAT', 'Normal', 60, 720), ('HEAT', 'Critical', 30, 360),
        ('ELECTRICITY', 'Normal', 30, 240), ('ELECTRICITY', 'Critical', 15, 120),
        ('ROADS', 'Low', 240, 1440), ('GARBAGE', 'Low', 480, 2880),
    ]
    for category, priority, reaction, resolution in sla_settings:
        sla_sql.append(
            'INSERT INTO sla_rule (id, category_code, city_code, priority, reaction_minutes,'
            ' resolution_minutes, valid_from, is_active) VALUES ('
            f"{sql_text(uid(f'sla:{category}:{priority}'))}, {sql_text(category)}, 'PERM',"
            f" {sql_text(priority)}, {reaction}, {resolution}, now(), true)"
            ' ON CONFLICT (id) DO UPDATE SET reaction_minutes = EXCLUDED.reaction_minutes,'
            ' resolution_minutes = EXCLUDED.resolution_minutes;')

    statements = static_sql + org_rows + facility_rows + address_rows + responsibility_sql \
        + employee_rows + team_sql + member_sql + sla_sql
    return statements, len(employees), len(org_rows)


def get_token():
    data = urllib.parse.urlencode({
        'grant_type': 'password',
        'client_id': 'contractor-cli',
        'client_secret': 'contractor-cli-local-secret',
        'username': 'city-admin-01',
        'password': 'Contractor!2026',
        'scope': 'openid',
    }).encode()
    request = urllib.request.Request(
        'http://localhost:8080/realms/contractor/protocol/openid-connect/token',
        data=data,
        headers={'Content-Type': 'application/x-www-form-urlencoded'},
        method='POST')
    with urllib.request.urlopen(request) as response:
        return json.load(response)['access_token']


def publish_all():
    try:
        token = get_token()
    except (urllib.error.URLError, KeyError) as error:
        print(f'seed: не удалось получить токен для публикации ({error}); запустите NSI и повторите с --no-publish=false')
        return

    for scope in SCOPES:
        request = urllib.request.Request(
            f'{NSI_URL}/api/v1/catalog/{scope}/publish',
            headers={'Authorization': 'Bearer ' + token},
            method='POST')
        try:
            with urllib.request.urlopen(request) as response:
                body = json.load(response)
                print(f'seed: {scope} опубликован, версия {body.get("catalogVersion")}')
        except urllib.error.HTTPError as error:
            print(f'seed: {scope} — ошибка публикации {error.code}: {error.read().decode()}')
        except urllib.error.URLError as error:
            print(f'seed: NSI недоступен ({error}); данные залиты, публикацию выполните после запуска сервиса')
            return


def main():
    publish = '--no-publish' not in sys.argv
    env = load_env()
    statements, employees, organizations = build_sql(env)

    psql('BEGIN;\n' + '\n'.join(statements) + '\nCOMMIT;\n')
    print(f'seed: записано — организаций {organizations}, сотрудников {employees}, запросов {len(statements)}')

    if publish:
        publish_all()


if __name__ == '__main__':
    main()
