# Локальное окружение

Инфраструктура MVP для локальной разработки: базы данных, Kafka, MinIO и по профилям —
Keycloak с OpenLDAP, Mailpit, Redis. Сами .NET-сервисы здесь не запускаются: их
поднимают вручную из IDE или через `dotnet run`, а к контейнерам они подключаются по `localhost`.

## Быстрый старт

```bash
# 1. Шаблон переменных окружения
cp deploy/.env.example deploy/.env

# 2. Основной профиль: 7 баз PostgreSQL, Kafka, MinIO
docker compose -f deploy/docker-compose.yml up -d

# 3. Проверить состояние
docker compose -f deploy/docker-compose.yml ps
```

`deploy/.env` в `.gitignore`: пароли в нём не коммитятся. Значения по умолчанию
пригодны только для локальной машины.

## Профили

| Профиль | Что поднимает | Когда нужен |
|---|---|---|
| `core` (по умолчанию) | PostgreSQL ×7, Kafka, MinIO | Всегда: сквозной скелет, маршрутизация, SLA |
| `auth` | Keycloak, OpenLDAP | Вход и роли (S-02, UI-01) |
| `mail` | Mailpit | Email-уведомления (U-03) |
| `cache` | Redis | В MVP не используется, зарезервирован |

```bash
docker compose -f deploy/docker-compose.yml --profile auth up -d
docker compose -f deploy/docker-compose.yml --profile auth --profile mail up -d
```

## Подключение сервисов

Каждому сервису соответствует своя база в собственных контейнере и томе.
Пользователь базы совпадает с именем сервиса, пароль — переменная `*_DB_PASSWORD` из `deploy/.env`.

| Сервис | База | Пользователь | Контейнер |
|---|---|---|---|
| Incident | `incident_db` | `incident_service` | `cs-postgres-incident` |
| Dispatch (PostGIS) | `dispatch_db` | `dispatch_service` | `cs-postgres-dispatch` |
| NSI (PostGIS) | `nsi_db` | `nsi_service` | `cs-postgres-nsi` |
| Billing | `billing_db` | `billing_service` | `cs-postgres-billing` |
| File Storage | `filestorage_db` | `filestorage_service` | `cs-postgres-filestorage` |
| Audit | `audit_db` | `audit_service` | `cs-postgres-audit` |
| Notify | `notify_db` | `notify_service` | `cs-postgres-notify` |

Строка подключения для сервиса из IDE, например для Incident:

```text
Host=localhost;Port=5433;Database=incident_db;Username=incident_service;Password=<INCIDENT_DB_PASSWORD>
```

PostGIS установлен в базах Dispatch и NSI — остальным сервисам геометрии не нужны.
PostgreSQL на хосте в контейнеры не входит: для внешних подключений к базам используются
внешние порты (например, 5433 у Incident), а не 5432 — этот порт может быть занят локальным PostgreSQL.

## MinIO

Отдельный init-контейнер создаёт приватный bucket `attachments` (имя задаётся `MINIO_BUCKET`).
Консоль администратора и API доступны из браузера; учётные данные — `MINIO_ROOT_USER` и `MINIO_ROOT_PASSWORD`.

## Keycloak и OpenLDAP

При старте Keycloak импортирует realm `contractor` из `keycloak/realm-export.json`:
роли `Resident`, `Dispatcher`, `Worker`, `Foreman`, `CityAdmin` и клиенты
`contractor-portal` (единое приложение по роли) и `contractor-services` (аудитория токенов сервисов).

OpenLDAP наполняется тестовыми сотрудниками из `ldap/init/50-users.ldif` разовым
контейнером `ldap-seed`: он запускается после открытия каталога, загружает записи
идемпотентно и завершается. Seed нельзя монтировать в bootstrap-копию образа — он делает
`chown` на этот каталог, а это ломает инициализацию; `ldap/seed.sh` содержит причину подробно.

### Вход в админ-консоль по http

Keycloak создаёт реалм `master` с `sslRequired=EXTERNAL`, поэтому на http-стенде консоль
и token endpoint отвечают «HTTPS required» — независимо от `--http-enabled=true`.
Наш реалм `contractor` импортируется с `sslRequired=none`, а `master` импортом не управляется.

После первого подъёма и после каждого `down -v` (пересоздание тома `postgres-keycloak-data`)
выполните:

```bash
./deploy/keycloak/allow-http-master.sh
```

Скрипт переводит `master` в `sslRequired=none` и перезапускает Keycloak, после чего
http://localhost:8080/admin/ открывается по `admin` / `KEYCLOAK_ADMIN_PASSWORD` из `deploy/.env`.

Сервер запускается с `--hostname=http://localhost:8080`, чтобы issuer в токенах был
предсказуемым и совпадал с настройкой шлюза; HTTPS на локальном стенде не терминируется.

### Веб-интерфейсы для разработки (профиль `tools`)

```bash
docker compose -f deploy/docker-compose.yml --profile tools up -d kafka-ui phpldapadmin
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

**Федерация LDAP ещё не настроена.** Для MVP нужно подключить OpenLDAP в Keycloak
через User Federation по ADR-016. Идентификаторы берутся из `entryUUID`, а не из читаемых
атрибутов — они не меняются при переименовании записи:

- `employeeId` ← `entryUUID` сотрудника (не `uid`);
- `organizationId` ← `entryUUID` записи организации, к которой относится сотрудник
  (`ou=ald,ou=organizations,…`, `ou=water,ou=organizations,…`);
- роль ← `title`.

Читаемые `uid` и `employeeNumber` остаются справочными: `uid` — для входа, `employeeNumber` — код организации для отладки.

Это часть задачи S-02, а не окружения:

1. Keycloak Console → User Federation → Add provider → LDAP.
2. Connection URL: `ldap://openldap:389`, bind DN: `cn=admin,dc=contractor,dc=local`,
   пароль — `LDAP_ADMIN_PASSWORD` из `.env`.
3. Users DN: `ou=employees,dc=contractor,dc=local`.
4. Мапперы атрибутов и ролей — по ADR-016: `entryUUID` → `employeeId`, `entryUUID` организации → `organizationId`, `title` → роль.

Проверить `entryUUID` организации:

```bash
docker exec cs-openldap ldapsearch -x -H ldap://localhost \
  -D 'cn=admin,dc=contractor,dc=local' -w "$LDAP_ADMIN_PASSWORD" \
  -b 'ou=organizations,dc=contractor,dc=local' '(objectClass=organization)' entryUUID o
```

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
docker compose -f deploy/docker-compose.yml down

# Остановить и удалить данные всех томов (базы, Kafka, MinIO, LDAP)
docker compose -f deploy/docker-compose.yml --profile auth --profile mail --profile cache down -v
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