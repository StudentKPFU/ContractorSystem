# File Storage Service

Сервис вложений: хранит **метаданные** файлов в PostgreSQL, а **байты** — в MinIO.
Файлы не проходят через сервис: клиент получает временную подписанную ссылку и загружает/читает
объект напрямую из хранилища.

## Как это работает

```text
1. POST /api/v1/uploads            → UploadSession + presigned PUT (15 минут)
2. PUT <uploadUrl>                 → клиент загружает байты прямо в MinIO
3. POST /api/v1/uploads/{id}/confirm
       HEAD объекта, сверка размера и MIME-типа, SHA-256
       → Attachment(Available) + AttachmentUploaded в Outbox
4. GET /api/v1/attachments/{id}/url → presigned GET (5 минут) после проверки прав
5. GET <url>                       → клиент скачивает байты напрямую из MinIO
```

- Бакет `attachments` приватный; анонимный GET запрещён.
- Права на просмотр: владелец или сотрудник (`Dispatcher`, `Worker`, `Foreman`, `CityAdmin`).
  Чужой житель получает `404`, чтобы нельзя было перебирать идентификаторы.
- Ключ объекта: `{ownerId}/{attachmentId}.{ext}`; расширение — из проверенного MIME-типа,
  клиентское имя файла не используется.

## Эндпоинты

| Прямо в сервисе (5105) | Через шлюз (5233) | Назначение |
|---|---|---|
| `POST /api/v1/uploads` | `/api/files/api/v1/uploads` | сессия загрузки и presigned PUT |
| `POST /api/v1/uploads/{id}/confirm` | `/api/files/api/v1/uploads/{id}/confirm` | подтверждение, метаданные, событие |
| `GET /api/v1/attachments/{id}/url` | `/api/files/api/v1/attachments/{id}/url` | presigned GET с проверкой прав |
| `GET /health` | — | healthcheck |

Шлюз уже маршрутизирует `/api/files/{**catch-all}` на `http://localhost:5105/` с политикой
`AuthenticatedUser` и срезает префикс `/api/files`.

## Конфигурация

`appsettings.json`:

| Секция | Что задаёт |
|---|---|
| `ConnectionStrings:FilestorageDb` | PostgreSQL, порт **5437**, база `filestorage_db` |
| `Minio:Endpoint` | адрес MinIO, по умолчанию `localhost:9000` |
| `Minio:Bucket` | `attachments` |
| `Minio:UploadUrlLifetime` / `ViewUrlLifetime` | 15 и 5 минут |
| `FileStorage:MaxSizeBytes` | 10 МиБ |
| `FileStorage:AllowedContentTypes` | `image/jpeg`, `image/png`, `application/pdf` |
| `Keycloak:Authority` / `Audience` | проверка JWT |
| `Database:AutoMigrate` | `true` только в Development |

Секреты MinIO в Development лежат в `appsettings.Development.json` и должны совпадать
с `MINIO_ROOT_USER`/`MINIO_ROOT_PASSWORD` из `deploy/.env`. На стенде — через переменные окружения
или секрет-стор.

## Запуск локально

```bash
cp deploy/.env.example deploy/.env        # если файла ещё нет

# Основные зависимости: 7 PostgreSQL, Kafka, MinIO (bucket создаёт minio-init)
docker compose -f deploy/docker-compose.yml up -d

# Keycloak + OpenLDAP + seed сотрудников
docker compose -f deploy/docker-compose.yml --profile auth up -d

# Сервис (миграции применятся сам в Development)
dotnet run --project src/Services/FileStorageService/FileStorageService.Api --launch-profile http

# Шлюз, если проверяем через него
dotnet run --project src/ApiGateway/ApiGateway --launch-profile http
```

Проверка, что сервис жив:

```bash
curl -s http://localhost:5105/health
```

## Как проверять вручную

### 1. Получить сессию

Войти в шлюз: `http://localhost:5233/`.

- сотрудник: `ald-dispatcher-01` / `Contractor!2026` (LDAP);
- житель: зарегистрироваться на странице входа Keycloak;
- регистрация в Keycloak разрешена, роль `Resident` выдаётся по умолчанию.

После входа взять cookie `Gateway.Auth` в DevTools → Application → Cookies и сохранить:

```bash
COOKIE="Gateway.Auth=<значение>"
```

Без cookie шлюз отвечает `302` на Keycloak — это ожидаемое поведение, а не ошибка File Storage.

```bash
curl -s -X POST http://localhost:5233/api/files/api/v1/uploads \
  -H "Content-Type: application/json" \
  -H "Cookie: $COOKIE" \
  -d '{"kind":"ReportPhoto","contentType":"image/jpeg","sizeBytes":1024}'
```

Ответ:

```json
{
  "uploadSessionId": "…",
  "uploadUrl": "http://localhost:9000/attachments/…",
  "expiresAt": "…",
  "maxSizeBytes": 10485760
}
```

### 2. Загрузить файл напрямую в MinIO

```bash
curl -s -X PUT "<uploadUrl>" \
  -H "Content-Type: image/jpeg" \
  --data-binary @photo.jpg
```

### 3. Подтвердить загрузку

```bash
curl -s -X POST http://localhost:5233/api/files/api/v1/uploads/<uploadSessionId>/confirm \
  -H "Cookie: $COOKIE"
```

Ожидается `200` и `attachmentId`, `status: "Available"`, `checksumSha256`.

### 4. Получить ссылку на просмотр и скачать

```bash
curl -s http://localhost:5233/api/files/api/v1/attachments/<attachmentId>/url \
  -H "Cookie: $COOKIE"

curl -s -o downloaded.jpg "<url>"
sha256sum photo.jpg downloaded.jpg    # суммы должны совпасть
```

Проверка чужого файла: взять cookie другого жителя (второй браузер/профиль) и запросить URL
того же `attachmentId` — должен быть `404`.

### 5. Посмотреть данные

```bash
docker exec -e PGPASSWORD="${FILESTORAGE_DB_PASSWORD}" cs-postgres-filestorage \
  psql -U filestorage_service -d filestorage_db \
  -c "select id, status, content_type, size_bytes, checksum_sha256 from attachment;" \
  -c "select event_type, aggregate_type, aggregate_id, published_at from outbox;"
```

- MinIO console: `http://localhost:9001`, креды из `deploy/.env`.
- События: Kafka UI под профилем `tools` (`http://localhost:8090`), топик `attachment.events`;
  либо `docker exec cs-kafka kafka-console-consumer …` (имя контейнера уточнить в compose).

## CORS

Браузер грузит и скачивает файлы **напрямую из MinIO**, поэтому preflight идёт на `localhost:9000`.
В compose задаётся:

```yaml
MINIO_API_CORS_ALLOW_ORIGIN: ${MINIO_API_CORS_ALLOW_ORIGIN:-*}
```

Для локальной разработки допустим `*`; на стенде укажите конкретный origin клиента, иначе
загрузка из браузера упрётся в CORS.

Проверка preflight:

```bash
curl -s -D - -o /dev/null -X OPTIONS "http://localhost:9000/attachments/probe.jpg" \
  -H "Origin: http://localhost:5173" \
  -H "Access-Control-Request-Method: PUT"
```

В ответе должен быть `Access-Control-Allow-Origin`.

Проверка конфигурации compose:

```bash
docker compose -f deploy/docker-compose.yml config -q
```

## Тесты

```bash
# Домен и контракты
dotnet test tests/Domain.Tests --filter "FullyQualifiedName~Files"
dotnet test tests/Contract.Tests --filter "FullyQualifiedName~AttachmentUploaded"

# Интеграционные: Testcontainers PostgreSQL + MinIO (образ elestio/minio:latest)
dotnet test tests/Integration.Tests --filter "FullyQualifiedName~Files"
```

Проверяются: выдача ссылки и реальный PUT, confirm с checksum, идемпотентность, отказы по размеру
и типу, истечение сессии, права владельца/сотрудника/чужого жителя, приватность бакета,
сквозной `correlationId` до события.

## Ограничения (MVP)

- **STUB-06**: Incident не проверяет `attachmentId` при создании обращения.
- **STUB-28**: вложение не привязано к инциденту/наряду; любой сотрудник видит любое доступное вложение.
- **STUB-29**: presigned PUT действует до истечения, поэтому до 15 минут после confirm файл можно
  перезаписать — checksum в БД разойдётся с содержимым.
- **STUB-30**: нет антивируса, TTL-очистки, журнала выдач; сессии, которые не подтвердили, не
  удаляются фоновой задачей.
- `tenantId` не заполняется (один город), см. решение по X-11.
- Presigned PUT не ограничивает размер и тип; они проверяются при confirm, невалидный объект удаляется.
