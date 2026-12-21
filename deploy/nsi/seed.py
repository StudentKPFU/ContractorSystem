#!/usr/bin/env python3
"""Seed NSI: GeoJSON-фикстура Казани (Деревня Универсиады) + проекция OpenLDAP.

Скрипт идемпотентен: строки пишутся через upsert по стабильным ключам, а идентификаторы
сотрудников и организаций берутся из entryUUID каталога, чтобы NSI и Keycloak совпадали
(ADR-016). Геометрия объектов, улиц и города загружается из GeoJSON-фикстуры в PostGIS.

Использование:
    ./deploy/nsi/seed.py                 # залить фикстуру и опубликовать все scope
    ./deploy/nsi/seed.py --reset         # предварительно очистить справочные таблицы NSI
    ./deploy/nsi/seed.py --no-publish    # только залить данные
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
FIXTURE_FILE = os.path.join(ROOT, 'deploy', 'nsi', 'fixtures', 'kzn-universiade.geojson')
LDAP_BASE = 'dc=contractor,dc=local'
NAMESPACE = uuid.UUID('2f8e3f0e-3b5f-4d0f-9a2f-6b7c8d9e0f11')
NSI_URL = 'http://localhost:5235'
NSI_DB_NAME = os.environ.get('NSI_DB_NAME', 'nsi_db')
SCOPES = ['Cities', 'CoverageAreas', 'Organizations', 'Categories', 'Facilities', 'Employees', 'Teams', 'SLARules']

ORG_META = {
    'ald': ('ManagementCompany', 'ООО «АЛД»'),
    'water': ('ResourceSupplier', 'МУП «Водоканал»'),
    'heat': ('ResourceSupplier', 'АО «Теплосеть»'),
    'electric': ('ResourceSupplier', 'АО «Электросети»'),
    'roads': ('RoadService', 'МБУ «Дорожная служба»'),
    'garbage': ('WasteOperator', 'ООО «Региональный оператор»'),
}

ORG_TYPES = [
    ('ManagementCompany', 'Управляющая компания', True, True, True),
    ('ResourceSupplier', 'Ресурсоснабжающая организация', True, True, True),
    ('RoadService', 'Дорожная служба', True, True, True),
    ('WasteOperator', 'Региональный оператор', True, True, True),
    ('CityDepartment', 'Городское подразделение', True, False, True),
]

CATEGORIES = [
    ('WATER', 'Авария водоснабжения', 'Normal', 24, 150),
    ('HEAT', 'Проблема с отоплением', 'Normal', 24, 150),
    ('ELECTRICITY', 'Проблема с электричеством', 'Normal', 24, 150),
    ('ROADS', 'Дорожное покрытие', 'Low', 48, 200),
    ('GARBAGE', 'Навал мусора', 'Low', 72, 300),
]

# Код вида объекта -> (наименование, вид геометрии, группа категорий, этажность, протяжённость).
ASSET_KINDS = [
    ('ApartmentBuilding', 'Жилой дом', 'Polygon', 'ЖКХ', True, False),
    ('ApartmentComplex', 'Жилой комплекс', 'MultiPolygon', 'ЖКХ', True, False),
    ('Courtyard', 'Придомовая территория', 'Polygon', 'Благоустройство', False, False),
    ('Park', 'Парк', 'Polygon', 'Благоустройство', False, False),
    ('Lawn', 'Газон', 'Polygon', 'Благоустройство', False, False),
    ('WaterPipe', 'Труба водоснабжения', 'LineString', 'Водоснабжение', False, True),
    ('WaterPipeNetwork', 'Сеть водоснабжения', 'MultiLineString', 'Водоснабжение', False, True),
    ('HeatPipe', 'Теплотрасса', 'LineString', 'Теплоснабжение', False, True),
    ('HeatPipeNetwork', 'Сеть теплоснабжения', 'MultiLineString', 'Теплоснабжение', False, True),
    ('ElectricCable', 'Кабельная линия', 'LineString', 'Электроснабжение', False, True),
    ('ElectricCableNetwork', 'Сеть электроснабжения', 'MultiLineString', 'Электроснабжение', False, True),
    ('Road', 'Участок дороги', 'LineString', 'Дороги', False, True),
    ('RoadNetwork', 'Дорожная сеть', 'MultiLineString', 'Дороги', False, True),
    ('Lift', 'Лифт', 'Point', 'ЖКХ', False, False),
    ('Well', 'Колодец', 'Point', 'Водоснабжение', False, False),
    ('StreetLight', 'Уличный светильник', 'Point', 'Освещение', False, False),
    ('WasteContainer', 'Контейнер для отходов', 'Point', 'Благоустройство', False, False),
]

ASSET_GEOMETRY = {code: geometry_kind for code, _, geometry_kind, *_ in ASSET_KINDS}

SLA_SETTINGS = [
    ('WATER', 'Normal', 60, 480), ('WATER', 'Critical', 30, 240),
    ('HEAT', 'Normal', 60, 720), ('HEAT', 'Critical', 30, 360),
    ('ELECTRICITY', 'Normal', 30, 240), ('ELECTRICITY', 'Critical', 15, 120),
    ('ROADS', 'Low', 240, 1440), ('GARBAGE', 'Low', 480, 2880),
]

RESET_SQL = """
TRUNCATE TABLE team_member, contractor_team_ref, employee, facility_responsibility,
    coverage_area_category, coverage_area, facility_address, facility, street, asset_kind,
    organization, organization_type, incident_category, sla_rule, sla_rule_version, outbox,
    nsi_catalog_version, city RESTART IDENTITY CASCADE;
"""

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
    return "'" + str(value).replace("'", "''") + "'"

def sql_geometry(geometry):
    return f"ST_SetSRID(ST_GeomFromGeoJSON({sql_text(json.dumps(geometry, ensure_ascii=False))}), 4326)"

def run(command, stdin=None):
    result = subprocess.run(command, input=stdin, text=True, capture_output=True)
    if result.returncode != 0:
        raise SystemExit(' '.join(command) + ' -> код ' + str(result.returncode) + ':\n' + result.stderr)
    return result

def psql(sql):
    run(['docker', 'exec', '-i', 'cs-postgres-nsi', 'psql', '-U', 'nsi_service', '-d', NSI_DB_NAME,
         '-v', 'ON_ERROR_STOP=1', '-q', '-t'], stdin=sql)

def ldap_entries(env, base, attributes):
    result = run(['docker', 'exec', 'cs-openldap', 'ldapsearch', '-x', '-H', 'ldap://localhost',
                  '-D', 'cn=admin,' + LDAP_BASE, '-w', env['LDAP_ADMIN_PASSWORD'],
                  '-b', base, '(objectClass=*)', '-LLL'] + attributes).stdout
    entries = []
    current = None
    unfolded = []
    for line in result.splitlines():
        if line.startswith(' ') and unfolded:
            unfolded[-1] += line[1:]
        else:
            unfolded.append(line)
    for line in unfolded:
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

def load_fixture():
    with open(FIXTURE_FILE, encoding='utf-8') as handle:
        collection = json.load(handle)
    if collection.get('type') != 'FeatureCollection':
        raise SystemExit('Фикстура NSI должна быть FeatureCollection')
    features = collection.get('features', [])
    city_features = [f for f in features if f['properties'].get('featureType') == 'city']
    street_features = [f for f in features if f['properties'].get('featureType') == 'street']
    facility_features = [f for f in features if f['properties'].get('featureType') == 'facility']
    coverage_features = [f for f in features if f['properties'].get('featureType') == 'coverageArea']
    if len(city_features) != 1:
        raise SystemExit('В фикстуре должен быть ровно один город')
    for feature in facility_features:
        props = feature['properties']
        kind = props.get('assetKindCode')
        geometry_type = feature['geometry']['type']
        if kind not in ASSET_GEOMETRY:
            raise SystemExit(f"Неизвестный вид объекта '{kind}' у {props.get('seedId')}")
        if ASSET_GEOMETRY[kind] != geometry_type:
            raise SystemExit(
                f"Вид '{kind}' требует геометрию {ASSET_GEOMETRY[kind]}, "
                f"а у {props.get('seedId')} — {geometry_type}")
    for feature in coverage_features:
        props = feature['properties']
        geometry_type = feature['geometry']['type']
        if geometry_type not in ('Polygon', 'MultiPolygon'):
            raise SystemExit(
                f"Зона {props.get('seedId')} должна быть Polygon/MultiPolygon, а не {geometry_type}")
    return city_features[0], street_features, facility_features, coverage_features

def build_sql(env):
    organizations = ldap_entries(env, 'ou=organizations,' + LDAP_BASE, ['entryUUID', 'ou', 'o'])
    employees = ldap_entries(env, 'ou=employees,' + LDAP_BASE, ['entryUUID', 'uid', 'cn', 'title', 'departmentNumber', 'employeeNumber'])
    city_feature, street_features, facility_features, coverage_features = load_fixture()

    city_props = city_feature['properties']
    city_code = city_props['code']
    city_id = uid('city:' + city_code)
    city_name = city_props['name']
    city_timezone = city_props['timezone']

    org_ids = {}
    org_names = {}
    org_rows = []
    for entry in organizations:
        code = entry.get('ou', [''])[0]
        if code in ('', 'organizations', 'employees'):
            continue
        org_id = entry['entryUUID'][0]
        org_ids[code] = org_id
        org_names[code] = entry.get('o', [code])[0]
        org_type, legal = ORG_META.get(code, ('ResourceSupplier', entry.get('o', [code])[0]))
        org_rows.append(
            'INSERT INTO organization (id, code, city_id, organization_type_code, legal_name, status,'
            ' is_independent_crew, valid_from) VALUES ('
            f"{sql_text(org_id)}, {sql_text(code)}, {sql_text(city_id)}, {sql_text(org_type)},"
            f" {sql_text(legal)}, 'Active', false, now()) ON CONFLICT (id) DO UPDATE SET"
            ' code = EXCLUDED.code, city_id = EXCLUDED.city_id,'
            ' organization_type_code = EXCLUDED.organization_type_code,'
            ' legal_name = EXCLUDED.legal_name;')

    static_sql = [
        'INSERT INTO city (id, code, name, timezone, boundary, is_active) VALUES ('
        f"{sql_text(city_id)}, {sql_text(city_code)}, {sql_text(city_name)}, {sql_text(city_timezone)},"
        f" {sql_geometry(city_feature['geometry'])}, true)"
        ' ON CONFLICT (id) DO UPDATE SET code = EXCLUDED.code, name = EXCLUDED.name,'
        ' timezone = EXCLUDED.timezone, boundary = EXCLUDED.boundary;',
    ]

    org_type_values = ', '.join(
        f"({sql_text(code)}, {sql_text(name)}, {'true' if can_own else 'false'},"
        f" {'true' if can_receive else 'false'}, {'true' if active else 'false'})"
        for code, name, can_own, can_receive, active in ORG_TYPES)
    static_sql.append(
        'INSERT INTO organization_type (code, name, can_own_coverage, can_receive_from_dispatch, is_active) VALUES '
        + org_type_values
        + ' ON CONFLICT (code) DO UPDATE SET name = EXCLUDED.name,'
        ' can_own_coverage = EXCLUDED.can_own_coverage,'
        ' can_receive_from_dispatch = EXCLUDED.can_receive_from_dispatch,'
        ' is_active = EXCLUDED.is_active;')


    category_values = ', '.join(
        f"({sql_text(uid('category:' + code))}, {sql_text(code)}, NULL, {sql_text(name)},"
        f" {sql_text(priority)}, {window}, {radius}, true)"
        for code, name, priority, window, radius in CATEGORIES)
    static_sql.append(
        'INSERT INTO incident_category (id, code, parent_code, name, default_priority,'
        ' duplicate_window_hours, duplicate_radius_meters, is_active) VALUES '
        + category_values
        + ' ON CONFLICT (id) DO UPDATE SET name = EXCLUDED.name,'
        ' default_priority = EXCLUDED.default_priority,'
        ' duplicate_window_hours = EXCLUDED.duplicate_window_hours,'
        ' duplicate_radius_meters = EXCLUDED.duplicate_radius_meters;')

    asset_kind_values = ', '.join(
        f"({sql_text(code)}, {sql_text(name)}, {sql_text(kind)}, {sql_text(group)},"
        f" {'true' if floors else 'false'}, {'true' if length else 'false'}, true)"
        for code, name, kind, group, floors, length in ASSET_KINDS)
    static_sql.append(
        'INSERT INTO asset_kind (code, name, geometry_kind, category_group, has_floors, has_length, is_active) VALUES '
        + asset_kind_values
        + ' ON CONFLICT (code) DO UPDATE SET name = EXCLUDED.name,'
        ' geometry_kind = EXCLUDED.geometry_kind, category_group = EXCLUDED.category_group,'
        ' has_floors = EXCLUDED.has_floors, has_length = EXCLUDED.has_length, is_active = true;')

    street_rows = []
    street_ids = {}
    for feature in street_features:
        props = feature['properties']
        seed_id = props['seedId']
        street_id = uid('street:' + seed_id)
        street_ids[props['name']] = street_id
        street_rows.append(
            'INSERT INTO street (id, city_id, name, name_full, centerline, is_active) VALUES ('
            f"{sql_text(street_id)}, {sql_text(city_id)}, {sql_text(props['name'])},"
            f" {sql_text(props.get('nameFull') or props['name'])}, {sql_geometry(feature['geometry'])}, true)"
            ' ON CONFLICT (id) DO UPDATE SET name = EXCLUDED.name, name_full = EXCLUDED.name_full,'
            ' centerline = EXCLUDED.centerline;')


    facility_rows = []
    address_rows = []
    responsibility_rows = []
    for feature in facility_features:
        props = feature['properties']
        seed_id = props['seedId']
        facility_id = uid('facility:' + seed_id)
        street_name = props.get('street')
        street_id = street_ids.get(street_name) if street_name else None
        if street_name and street_id is None:
            raise SystemExit(f"Улица '{street_name}' из {seed_id} отсутствует в фикстуре")
        floor = props.get('floors')
        year_built = props.get('yearBuilt')
        length = props.get('lengthMeters')
        area = props.get('areaSqm')
        facility_rows.append(
            'INSERT INTO facility (id, city_id, asset_kind_code, name, description, length_meters,'
            ' area_sqm, floors, year_built, street_id, location_text, shape, is_active, updated_at) VALUES ('
            f"{sql_text(facility_id)}, {sql_text(city_id)}, {sql_text(props['assetKindCode'])},"
            f" {sql_text(props['name'])}, {sql_text(props['description']) if props.get('description') else 'NULL'},"
            f" {length if length is not None else 'NULL'}, {area if area is not None else 'NULL'},"
            f" {floor if floor is not None else 'NULL'}, {year_built if year_built is not None else 'NULL'},"
            f" {sql_text(street_id) if street_id else 'NULL'},"
            f" {sql_text(props['locationText']) if props.get('locationText') else 'NULL'},"
            f" {sql_geometry(feature['geometry'])}, true, now())"
            ' ON CONFLICT (id) DO UPDATE SET asset_kind_code = EXCLUDED.asset_kind_code,'
            ' name = EXCLUDED.name, description = EXCLUDED.description,'
            ' length_meters = EXCLUDED.length_meters, area_sqm = EXCLUDED.area_sqm,'
            ' floors = EXCLUDED.floors, year_built = EXCLUDED.year_built,'
            ' street_id = EXCLUDED.street_id, location_text = EXCLUDED.location_text,'
            ' shape = EXCLUDED.shape, is_active = true, updated_at = now();')
        if street_name and props.get('house'):
            address_rows.append(
                'INSERT INTO facility_address (id, facility_id, street, house, is_primary) VALUES ('
                f"{sql_text(uid('address:' + seed_id))}, {sql_text(facility_id)},"
                f" {sql_text(street_name)}, {sql_text(props['house'])}, true)"
                ' ON CONFLICT (id) DO UPDATE SET street = EXCLUDED.street, house = EXCLUDED.house;')
        seen_categories = set()
        for responsibility in props.get('responsibilities', []):
            category = responsibility['categoryCode']
            if category in seen_categories:
                raise SystemExit(f'Дубль ответственности {category} у {seed_id}')
            seen_categories.add(category)
            org_code = responsibility['organizationCode']
            if org_code not in org_ids:
                raise SystemExit(f"Организация '{org_code}' из {seed_id} отсутствует в LDAP")
            responsibility_rows.append(
                'INSERT INTO facility_responsibility (id, facility_id, category_code, organization_id,'
                ' priority, valid_from, assigned_by, created_at) VALUES ('
                f"{sql_text(uid(f'responsibility:{seed_id}:{category}'))}, {sql_text(facility_id)},"
                f" {sql_text(category)}, {sql_text(org_ids[org_code])}, {int(responsibility.get('priority', 0))},"
                " now(), 'Nsi', now()) ON CONFLICT (id) DO UPDATE SET"
                ' organization_id = EXCLUDED.organization_id, priority = EXCLUDED.priority,'
                ' valid_to = NULL;')


    coverage_rows = []
    coverage_category_rows = []
    known_categories = {code for code, *_ in CATEGORIES}
    for feature in coverage_features:
        props = feature['properties']
        seed_id = props['seedId']
        org_code = props['organizationCode']
        if org_code not in org_ids:
            raise SystemExit(f"Организация '{org_code}' зоны {seed_id} отсутствует в LDAP")
        categories = props.get('categories', [])
        unknown = [category for category in categories if category not in known_categories]
        if unknown:
            raise SystemExit(f"Неизвестные категории зоны {seed_id}: {unknown}")
        covers_all = bool(props.get('coversAllCategories', False))
        valid_from = f"{sql_text(props['validFrom'])}::timestamptz" if props.get('validFrom') else 'now()'
        valid_to = f"{sql_text(props['validTo'])}::timestamptz" if props.get('validTo') else 'NULL'
        coverage_id = uid('coverage:' + seed_id)
        coverage_rows.append(
            'INSERT INTO coverage_area (id, city_id, organization_id, name, shape, priority,'
            ' covers_all_categories, valid_from, valid_to, catalog_version_id) VALUES ('
            f"{sql_text(coverage_id)}, {sql_text(city_id)}, {sql_text(org_ids[org_code])},"
            f" {sql_text(props['name'])}, {sql_geometry(feature['geometry'])},"
            f" {int(props.get('priority', 0))}, {'true' if covers_all else 'false'},"
            f" {valid_from}, {valid_to}, NULL)"
            ' ON CONFLICT (id) DO UPDATE SET city_id = EXCLUDED.city_id,'
            ' organization_id = EXCLUDED.organization_id, name = EXCLUDED.name,'
            ' shape = EXCLUDED.shape, priority = EXCLUDED.priority,'
            ' covers_all_categories = EXCLUDED.covers_all_categories,'
            ' valid_from = EXCLUDED.valid_from, valid_to = EXCLUDED.valid_to,'
            ' catalog_version_id = NULL;')
        for category in categories:
            coverage_category_rows.append(
                'INSERT INTO coverage_area_category (coverage_area_id, category_code) VALUES ('
                f"{sql_text(coverage_id)}, {sql_text(category)}) ON CONFLICT DO NOTHING;")

    employee_rows = []
    employee_rows = []
    by_uid = {}
    for entry in employees:
        employee_uid = entry.get('uid', [''])[0]
        by_uid[employee_uid] = entry['entryUUID'][0]
        title = entry.get('title', ['Other'])[0]
        org_code = entry.get('employeeNumber', [''])[0]
        department = entry.get('departmentNumber', [''])[0] or org_ids.get(org_code, '')
        if not department:
            continue
        role = title if title in ('Dispatcher', 'Worker', 'Foreman') else 'Other'
        can_be_lead = role in ('Foreman', 'Dispatcher') or employee_uid == 'ald-worker-02'
        employee_rows.append(
            'INSERT INTO employee (id, organization_id, display_name, role, can_be_lead, status,'
            ' valid_from, updated_at) VALUES ('
            f"{sql_text(entry['entryUUID'][0])}, {sql_text(department)},"
            f" {sql_text(entry.get('cn', [employee_uid])[0])}, {sql_text(role)},"
            f" {'true' if can_be_lead else 'false'}, 'Active', now(), now())"
            ' ON CONFLICT (id) DO UPDATE SET organization_id = EXCLUDED.organization_id,'
            ' role = EXCLUDED.role, display_name = EXCLUDED.display_name,'
            ' can_be_lead = EXCLUDED.can_be_lead, status = EXCLUDED.status;')

    team_sql = []
    member_sql = []
    for org_code in sorted(org_ids):
        foremen = sorted(employee_uid for employee_uid in by_uid if employee_uid.startswith(org_code + '-foreman-'))
        workers = sorted(employee_uid for employee_uid in by_uid if employee_uid.startswith(org_code + '-worker-'))
        if not foremen or not workers:
            continue
        short_name = org_names.get(org_code, org_code)
        for index, foreman_uid in enumerate(foremen[:2]):
            crew_workers = workers[index * 3:(index + 1) * 3]
            if not crew_workers:
                continue
            members = [foreman_uid] + crew_workers
            team_id = uid(f'team:{org_code}-{index + 1}')
            team_sql.append(
                'INSERT INTO contractor_team_ref (id, organization_id, name, kind, foreman_user_id,'
                ' member_count, is_active) VALUES ('
                f"{sql_text(team_id)}, {sql_text(org_ids[org_code])},"
                f" {sql_text(f'Бригада {short_name} №{index + 1}')}, 'Crew',"
                f" {sql_text(by_uid[foreman_uid])}, {len(members)}, true)"
                ' ON CONFLICT (id) DO UPDATE SET name = EXCLUDED.name,'
                ' foreman_user_id = EXCLUDED.foreman_user_id, member_count = EXCLUDED.member_count,'
                ' is_active = true;')
            for member_uid in members:
                member_role = 'Foreman' if member_uid == foreman_uid else 'Worker'
                member_sql.append(
                    'INSERT INTO team_member (team_id, employee_id, role_in_team, is_active, joined_at)'
                    f" VALUES ({sql_text(team_id)}, {sql_text(by_uid[member_uid])},"
                    f" {sql_text(member_role)}, true, now())"
                    ' ON CONFLICT (team_id, employee_id) DO UPDATE SET'
                    ' role_in_team = EXCLUDED.role_in_team, is_active = true, left_at = NULL;')

    sla_sql = []
    for category, priority, reaction, resolution in SLA_SETTINGS:
        sla_sql.append(
            'INSERT INTO sla_rule (id, category_code, city_code, priority, reaction_minutes,'
            ' resolution_minutes, valid_from, is_active) VALUES ('
            f"{sql_text(uid(f'sla:{category}:{priority}'))}, {sql_text(category)}, {sql_text(city_code)},"
            f" {sql_text(priority)}, {reaction}, {resolution}, now(), true)"
            ' ON CONFLICT (id) DO UPDATE SET reaction_minutes = EXCLUDED.reaction_minutes,'
            ' resolution_minutes = EXCLUDED.resolution_minutes, is_active = true;')


    validation_sql = """
DO $$
BEGIN
    IF EXISTS (
        SELECT 1 FROM facility f
        JOIN asset_kind k ON k.code = f.asset_kind_code
        WHERE f.shape IS NOT NULL
          AND (NOT ST_IsValid(f.shape) OR GeometryType(f.shape) <> upper(k.geometry_kind))
    ) THEN
        RAISE EXCEPTION 'Геометрия объекта невалидна или не совпадает с видом объекта';
    END IF;
    IF EXISTS (SELECT 1 FROM street WHERE centerline IS NOT NULL AND NOT ST_IsValid(centerline)) THEN
        RAISE EXCEPTION 'Осевая линия улицы невалидна';
    END IF;
    IF EXISTS (SELECT 1 FROM city WHERE boundary IS NOT NULL AND NOT ST_IsValid(boundary)) THEN
        RAISE EXCEPTION 'Граница города невалидна';
    END IF;
    IF EXISTS (
        SELECT 1 FROM coverage_area
        WHERE NOT ST_IsValid(shape) OR GeometryType(shape) NOT IN ('POLYGON', 'MULTIPOLYGON')
    ) THEN
        RAISE EXCEPTION 'Геометрия зоны обслуживания невалидна';
    END IF;
END $$;
"""

    statements = (static_sql + org_rows + street_rows + facility_rows + address_rows
                  + responsibility_rows + coverage_rows + coverage_category_rows
                  + employee_rows + team_sql + member_sql + sla_sql + [validation_sql])
    counts = {
        'organizations': len(org_rows),
        'employees': len(employee_rows),
        'teams': len(team_sql),
        'streets': len(street_rows),
        'facilities': len(facility_rows),
        'addresses': len(address_rows),
        'responsibilities': len(responsibility_rows),
        'coverage_areas': len(coverage_rows),
        'coverage_categories': len(coverage_category_rows),
    }
    return statements, counts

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
        print(f'seed: не удалось получить токен для публикации ({error}); запустите NSI/Keycloak и повторите публикацию')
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
    reset = '--reset' in sys.argv
    publish = '--no-publish' not in sys.argv
    env = load_env()
    statements, counts = build_sql(env)
    sql = 'BEGIN;\n' + (RESET_SQL if reset else '') + '\n'.join(statements) + '\nCOMMIT;\n'
    psql(sql)
    print('seed: записано — ' + ', '.join(f'{key} {value}' for key, value in counts.items())
          + f', запросов {len(statements)}')
    if publish:
        publish_all()

if __name__ == '__main__':
    main()
