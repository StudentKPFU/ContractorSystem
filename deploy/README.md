# Локальное окружение

Инфраструктура MVP для локальной разработки: базы данных, ClickHouse, Kafka, MinIO и по профилям —
Keycloak с OpenLDAP, Mailpit, Redis. Сами .NET-сервисы здесь не запускаются: их
поднимают вручную из IDE или через `dotnet run`, а к контейнерам они подключаются по `localhost`.

## Быстрый старт

```bash
# 1. Шаблон переменных окружения
cp deploy/.env.example deploy/.env

# 2. Основной профиль: 6 баз PostgreSQL, ClickHouse, Kafka, MinIO
docker compose --env-file deploy/.env -f deploy/docker-compose.yml up -d

# 3. Проверить состояние
docker compose --env-file deploy/.env -f deploy/docker-compose.yml ps
```

`deploy/.env` в `.gitignore`: пароли в нём не коммитятся. Значения по умолчанию
пригодны только для локальной машины.

## Профили

| Профиль | Что поднимает | Когда нужен |
|---|---|---|
| `core` (по умолчанию) | PostgreSQL ×6, ClickHouse, Kafka, MinIO | Всегда: сквозной скелет, маршрутизация, SLA, журнал аудита |
| `auth` | Keycloak, OpenLDAP | Вход и роли (S-02, UI-01) |
| `mail` | Mailpit | Email-уведомления (U-03) |
| `cache` | Redis | В MVP не используется, зарезервирован |

```bash
docker compose --env-file deploy/.env -f deploy/docker-compose.yml --profile auth up -d
docker compose --env-file deploy/.env -f deploy/docker-compose.yml --profile auth --profile mail up -d
```

## Подключение сервисов

Каждому сервису соответствует своё хранилище в отдельном контейнере и томе.
Пароли PostgreSQL-пользователей задаются переменными `*_DB_PASSWORD` из `deploy/.env`.

| Сервис | База | Пользователь | Контейнер |
|---|---|---|---|
| Incident | `incident_db` | `incident_service` | `cs-postgres-incident` |
| Dispatch (PostGIS) | `dispatch_db` | `dispatch_service` | `cs-postgres-dispatch` |
| NSI (PostGIS) | `nsi_db` | `nsi_service` | `cs-postgres-nsi` |
| Billing | `billing_db` | `billing_service` | `cs-postgres-billing` |
| File Storage | `filestorage_db` | `filestorage_service` | `cs-postgres-filestorage` |
| Notify | `notify_db` | `notify_service` | `cs-postgres-notify` |

Строка подключения для сервиса из IDE, например для Incident:

```text
Host=localhost;Port=5433;Database=incident_db;Username=incident_service;Password=<INCIDENT_DB_PASSWORD>
```

PostGIS установлен в базах Dispatch и NSI — остальным сервисам геометрии не нужны.
PostgreSQL на хосте в контейнеры не входит: для внешних подключений к базам используются
внешние порты (например, 5433 у Incident), а не 5432 — этот порт может быть занят локальным PostgreSQL.

## ClickHouse — Audit Service

ClickHouse хранит журнал событий Audit Service. По умолчанию доступны HTTP на `8123`
и native protocol на `9002`; внутри сети Compose сервис доступен как `clickhouse:8123`
и `clickhouse:9000`. Пользователь и пароль берутся из `CLICKHOUSE_USER` и
`CLICKHOUSE_PASSWORD`. DDL таблиц находится в
[`clickhouse/init/001-audit.sql`](clickhouse/init/001-audit.sql) и применяется при
первой инициализации пустого тома `clickhouse-data`.

Схема использует append-only `MergeTree`: физические повторы события сохраняются,
а выдача должна логически дедуплицировать их по `event_id` и отдельно обнаруживать
повторы с несовпадающим SHA-256. Kafka остаётся источником offsets consumer group Audit.

Для тома, созданного до добавления индекса `event_id_bloom`, один раз примените
[`clickhouse/migrations/002-event-id-index.sql`](clickhouse/migrations/002-event-id-index.sql)
к базе `audit`. Материализация индекса обрабатывает существующие части таблицы в фоне.

Audit Service читает шесть обычных бизнес-топиков группы `audit`; DLQ в журнал не входят.
Для запуска API локально задайте `ClickHouse__BaseUrl=http://localhost:8123/`,
`ClickHouse__Username`, `ClickHouse__Password` и при необходимости
`AuditKafka__BootstrapServers=localhost:9092`. Параметр `ClickHouse__Password`
должен совпадать с `CLICKHOUSE_PASSWORD` из `deploy/.env`.

Для поиска через шлюз запустите API на `http://localhost:5108`. Маршрут
`GET /api/audit/events?aggregateType=Report&aggregateId=<id>&limit=100` доступен только
CityAdmin. Ответ содержит `events` и `nextCursor`; передайте курсор в параметре
`cursor` для следующей страницы. Без курсора выдача начинается с первого события.
API проверяет JWT с `Keycloak:Authority` и `Keycloak:Audience` (по умолчанию локальный
realm `contractor` и `contractor-api`). `/health` проверяет ClickHouse и Kafka,
`/health/live` проверяет доступность процесса.

## MinIO

Отдельный init-контейнер создаёт приватный bucket `attachments` (имя задаётся `MINIO_BUCKET`).
Консоль администратора и API доступны из браузера; учётные данные — `MINIO_ROOT_USER` и `MINIO_ROOT_PASSWORD`.

Браузер загружает и скачивает вложения напрямую из MinIO, поэтому для него настроен CORS:
`MINIO_API_CORS_ALLOW_ORIGIN` (по умолчанию `*` только для локальной разработки; на стенде задайте
конкретный origin). Подробнее — [File Storage Service](../src/Services/FileStorageService/README.md).

## Keycloak и OpenLDAP

При старте Keycloak импортирует realm `contractor` из `keycloak/realm-export.json`:
роли `Resident`, `Dispatcher`, `Worker`, `Foreman`, `CityAdmin` и клиенты
`contractor-gateway` (BFF шлюза, Authorization Code), `contractor-api` (audience токенов API)
и `contractor-services` (служебный клиент).

Роли в токене берутся из **realm-ролей** Keycloak: claim `roles` заполняет realm-role mapper
клиента `contractor-gateway`, поэтому шлюз и Incident читают одно и то же поле. В claim попадают
все realm-роли пользователя, включая служебные (`default-roles-contractor`, `offline_access`,
`uma_authorization`); политики проверяют конкретные имена.

`Resident` не входит в `default-roles-contractor` (иначе роль получали бы все), но житель
определяется **членством в группе `residents`**: она перечислена в `defaultGroups`, поэтому
самозарегистрировавшийся пользователь сразу получает роль через группу.

Сотрудники из LDAP при импорте тоже попадают в группу — `sync-roles.sh` снимает у них
членство в `residents` и прямую роль `Resident`, а роль выдаёт по LDAP-атрибуту `title`
(маппер `userRole ← title`):

```bash
./deploy/keycloak/sync-roles.sh                      # сотрудники: role ← userRole (title), группа снимается
./deploy/keycloak/create-resident.sh resident-01 'Resident!2026'   # житель + группа residents
```

Оба скрипта идемпотентны и запускаются с хоста после подъёма профиля `auth`.
Запускайте `sync-roles.sh` после добавления сотрудников в LDAP: до него новый сотрудник
формально остаётся в группе жителей.
Имя и фамилия при создании жителя обязательны: без них Keycloak отвечает
«Account is not fully set up» на входе.

OpenLDAP наполняется тестовыми сотрудниками из `ldap/init/50-users.ldif` разовым
контейнером `ldap-seed`: он запускается после открытия каталога, загружает записи
идемпотентно и завершается. Seed нельзя монтировать в bootstrap-копию образа — он делает
`chown` на этот каталог, а это ломает инициализацию; `ldap/seed.sh` содержит причину подробно.

### Вход в админ-консоль по http

Keycloak создаёт реалм `master` с `sslRequired=EXTERNAL`, поэтому на http-стенде консоль
и token endpoint отвечают «HTTPS required» — независимо от `--http-enabled=true`.
Наш реалм `contractor` импортируется с `sslRequired=none`, а `master` импортом не управляется.

Это исправляется автоматически: init-контейнер `keycloak-init` (профиль `auth`) поднимается
после Keycloak, ждёт Admin API и переводит `master` в `sslRequired=none` через `kcadm`.
Руками ничего запускать не нужно — правило применяется при каждом `up -d` профиля `auth`,
включая первый подъём и любой `down -v`.

Почему так, а не флагом сервера: опции «выключить HTTPS для реалма» в Keycloak нет,
`sslRequired` — настройка реалма. При этом `EXTERNAL` требует HTTPS только для внешних
запросов: запросы с loopback проходят. `keycloak-init` делит сетевой namespace с Keycloak
(`network_mode: service:keycloak`), поэтому `kcadm` ходит на `127.0.0.1` и логинится даже
до изменения настройки. Дальше это обычный Admin API — кеш реалма инвалидируется сразу,
перезапуск сервера не нужен.

Проверить состояние:

```bash
docker logs cs-keycloak-init          # «реалм master переведён в sslRequired=NONE»
curl -s -o /dev/null -w '%{http_code}\n' -X POST \
  http://localhost:8080/realms/master/protocol/openid-connect/token \
  -d grant_type=password -d client_id=admin-cli -d username=admin -d password=<пароль>   # 200
```

Сервер запускается с `--hostname=http://localhost:8080`, чтобы issuer в токенах был
предсказуемым и совпадал с настройкой шлюза; HTTPS на локальном стенде не терминируется.
В проде TLS терминируется на входе, и `master` остаётся `EXTERNAL`.

### Веб-интерфейсы для разработки (профиль `tools`)

```bash
docker compose --env-file deploy/.env -f deploy/docker-compose.yml --profile tools up -d kafka-ui phpldapadmin
```

| Интерфейс | Адрес | Что смотреть |
|---|---|---|
| Kafka UI | http://localhost:8090 | топики, партиции, сообщения, consumer groups |
| phpLDAPadmin | http://localhost:8091 | сотрудники и организации; логин `cn=admin,dc=contractor,dc=local` |

Оба сервиса скрыты профилем `tools` и в обычный запуск не входят.


Проверить сотрудников:

```bash
docker exec cs-openldap ldapsearch -x -H ldap://localhost \
  -D 'cn=admin,dc=contractor,dc=local' -w "$LDAP_ADMIN_PASSWORD" \
  -b 'ou=employees,dc=contractor,dc=local' '(uid=*)' entryUUID uid title employeeNumber
```

Федерация OpenLDAP настраивается импортом: провайдер `Corporate-AD` и его мапперы лежат
в `keycloak/realm-export.json` вложенными в `subComponents` провайдера, поэтому свежий том
`postgres-keycloak-data` сразу получает рабочую федерацию — руками в консоли ничего добавлять
не нужно.

Идентификаторы берутся из `entryUUID`, а не из читаемых атрибутов — они не меняются
при переименовании записи:

- `employeeId` ← `entryUUID` сотрудника (не `uid`);
- `organizationId` ← `entryUUID` записи организации, к которой относится сотрудник
  (`ou=ald,ou=organizations,…`, `ou=water,ou=organizations,…`);
- роль ← `title`.

Мапперы в экспорте:

| LDAP-атрибут | Атрибут пользователя |
|---|---|
| `entryUUID` | `employeeId` |
| `departmentNumber` | `organizationId` |
| `title` | `userRole` |
| `uid` | `username` |
| `mail` | `email` |
| `cn`, `sn` | `firstName`, `lastName` |

Роли попадают в токен claim-маппером `roles` (протокол-мапперы клиентов `contractor-gateway`
и `contractor-portal`); читаемые `uid` и `employeeNumber` остаются справочными.

Проверить, что федерация поднялась:

Проверить `entryUUID` организации в каталоге:

```bash
docker exec cs-openldap ldapsearch -x -H ldap://localhost \
  -D 'cn=admin,dc=contractor,dc=local' -w "$LDAP_ADMIN_PASSWORD" \
  -b 'ou=organizations,dc=contractor,dc=local' '(objectClass=organization)' entryUUID o
```

## NSI: seed и публикация справочников

`deploy/nsi/seed.py` наполняет NSI данными Казани (Деревня Универсиады) и проецирует каталог:

- город `KZN` (Казань, `Europe/Moscow`) с границей из GeoJSON;
- статические справочники: типы организаций, категории, виды объектов (Point/LineString/
  MultiLineString/Polygon/MultiPolygon), нормативы SLA;
- объекты, улицы и ответственности из `deploy/nsi/fixtures/kzn-universiade.geojson`:
  реальные улицы Деревни Универсиады (Академика Парина, Хусаина Мавлютова, проспект Победы),
  жилые дома, дворы, дороги, водопровод, теплосеть, электросети, точечные объекты;
  геометрия загружается в PostGIS с проверкой `ST_IsValid` и соответствия виду объекта;
  также загружаются зоны обслуживания (`coverageArea`) для зонального fallback маршрутизации;
- из OpenLDAP по `entryUUID`: организации `ald`, `water`, `heat`, `electric`, `roads`, `garbage`,
  сотрудники и бригады (по две бригады по 4 человека на организацию);
- после записи публикует версии всех scope через `POST /api/v1/catalog/{scope}/publish`.

Скрипт идемпотентен: повторный запуск обновляет строки по стабильным ключам и публикует
новую версию. Для чистого стенда используйте пересоздание томов и `--reset`:

```bash
docker compose --env-file deploy/.env -f deploy/docker-compose.yml --profile auth down -v
docker compose --env-file deploy/.env -f deploy/docker-compose.yml --profile auth up -d
./deploy/keycloak/sync-roles.sh                      # нужна роль CityAdmin
./deploy/nsi/seed.py --reset                         # очистить справочники NSI и залить фикстуру
./deploy/nsi/seed.py --no-publish                    # только данные, без публикации
```

Публикация идёт от `city-admin-01` через клиент `contractor-cli` (direct grants только для
локального стенда). Источник улиц и ориентиров — OpenStreetMap (ODbL); объекты и сети —
учебная схема для демонстрации маршрутизации. У `ald-worker-02` выставлен `CanBeLead`,
чтобы проверить назначение части бригады с главным, отличным от штатного бригадира.

## Kafka

Один брокер в KRaft-режиме без ZooKeeper (ADR-018). Топики создаёт init-контейнер
из таблиц «Топики» и «Служебные топики» в [docs/events/catalog.md](../docs/events/catalog.md):
каталог — единственный источник истины, новых топиков в compose не заводим.
Служебные топики — DLQ-топики вида `{topic}.dlq` и резервный `outbox.dlq`: в них попадают
события, которые публикатор не смог отправить за отведённое число попыток.
Сообщения в DLQ разбираются вручную и не блокируют очередь.

## Остановка и очистка

```bash
# Остановить, данные сохранить
docker compose --env-file deploy/.env -f deploy/docker-compose.yml down

# Остановить и удалить данные всех томов (базы, Kafka, MinIO, LDAP)
docker compose --env-file deploy/.env -f deploy/docker-compose.yml --profile auth --profile mail --profile cache down -v
```

`down -v` удаляет базы и загруженные файлы — после него всё создаётся заново.

## Проверки в CI

Те же проверки, что запускает GitHub Actions, можно прогнать локально:

```bash
node deploy/ci/check-schemas.mjs                     # схемы, манифест контрактов
node deploy/ci/generate-contracts.mjs                # пересобрать deploy/ci/contracts.yml
dotnet format ContractorSystem.slnx --verify-no-changes --severity info
```

- `contracts.yml` генерируется из каталога событий; вручную правятся только
  `implemented` (определяется по наличию C#-класса) — всё остальное пересобирается.
- Новая схема контракта: файл в `docs/events/contracts/<путь>/`, копия в `contracts/<путь>/`,
  затем `node deploy/ci/generate-contracts.mjs`.
