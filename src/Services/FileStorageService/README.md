# File Storage Service

Сервис вложений: хранит **метаданные** файлов в PostgreSQL, а **байты** — в MinIO.
Файлы не проходят через сервис: клиент получает временную подписанную ссылку и загружает/читает
объект напрямую из хранилища.

## Как это работает

```text
1. POST /api/v1/uploads            → UploadSession + presigned POST-политика (15 минут)
2. POST <upload.url>               → клиент отправляет multipart-форму напрямую в MinIO
   (сначала поля upload.fields, последним файл в поле file)
3. POST /api/v1/uploads/{id}/confirm
       HEAD объекта, сверка размера и MIME-типа, SHA-256
       → Attachment(Available) + AttachmentUploaded в Outbox
4. GET /api/v1/attachments/{id}/url → presigned GET (5 минут) после проверки прав
5. GET <url>                       → клиент скачивает байты напрямую из MinIO
```

- Политика фиксирует ключ, MIME-тип, срок и **точный размер**: файл другого размера MinIO
  отклоняет до сохранения.
- Бакет `attachments` приватный; анонимный GET запрещён.
- Права на просмотр: владелец или сотрудник (`Dispatcher`, `Worker`, `Foreman`, `CityAdmin`).
  Чужой житель получает `404`, чтобы нельзя было перебирать идентификаторы.
- Ключ объекта: `{ownerId}/{attachmentId}.{ext}`; расширение — из проверенного MIME-типа,
  клиентское имя файла не используется.
- Квоты: у жителя не больше 10 активных сессий и 100 МиБ подтверждённых вложений. Сотрудники,
  загружающие фото и акты к отчётам, квотами не ограничены. Незавершённые сессии и их объекты
  удаляются фоновой очисткой.

## Эндпоинты

| Прямо в сервисе (5105) | Через шлюз (5233) | Назначение |
|---|---|---|
| `POST /api/v1/uploads` | `/api/files/api/v1/uploads` | сессия загрузки и presigned POST-политика |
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
| `Minio:UploadPolicyLifetime` / `ViewUrlLifetime` | 15 и 5 минут |
| `FileStorage:MaxSizeBytes` | 10 МиБ |
| `FileStorage:MaxActiveUploadSessionsPerUser` | 10 активных сессий у жителя |
| `FileStorage:MaxStoredBytesPerUser` | 100 МиБ подтверждённых вложений у жителя |
| `FileStorage:CleanupInterval` / `CleanupGracePeriod` | 5 и 10 минут |
| `FileStorage:CleanupBatchSize` | 50 сессий за цикл |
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

## Как проверять вручную (PowerShell на Windows)

> `curl` в PowerShell — алиас `Invoke-WebRequest`, поэтому ниже **`curl.exe`**.
> `jq` не нужен: JSON разбирается через `ConvertFrom-Json`.

`photo.jpg` заранее не нужен: содержимое файла сервис не проверяет (антивирус и magic bytes —
после MVP), важны только фактический размер и `Content-Type`. `sizeBytes` — заявленный размер;
политика MinIO разрешает загрузку **ровно этого размера**. Если файл другого размера, MinIO
вернёт `403` с «Policy Condition failed», и объект не сохранится.

### 1. Подготовить файл и cookie

```powershell
# ровно 1024 байта; для реальной картинки замените путь ниже
$path = Join-Path $PWD "photo.jpg"
[IO.File]::WriteAllBytes($path, [byte[]]::new(1024))

# свой файл:
# $path = "C:\photos\real.jpg"
# $contentType = "image/png"   # или image/jpeg, application/pdf

$contentType = "image/jpeg"
$size = (Get-Item $path).Length
```

Войти в шлюз: `http://localhost:5233/`.

- сотрудник: `ald-dispatcher-01` / `Contractor!2026` (LDAP);
- житель: зарегистрироваться на странице входа Keycloak (роль `Resident` по умолчанию).

В DevTools → Application → Cookies → `localhost:5233` скопировать `Gateway.Auth`:

```powershell
$cookie = "Gateway.Auth=<значение>"
```

### 2. Создать сессию загрузки

```powershell
$body = @{ kind = "ReportPhoto"; contentType = $contentType; sizeBytes = $size } | ConvertTo-Json -Compress
$bodyFile = Join-Path $env:TEMP "upload.json"
[IO.File]::WriteAllText($bodyFile, $body)

$upload = curl.exe -s -X POST "http://localhost:5233/api/files/api/v1/uploads" `
  -H "Content-Type: application/json" `
  -H "Cookie: $cookie" `
  --data-binary "@$bodyFile" | ConvertFrom-Json

$upload | Format-List
$upload.upload.fields | Format-List
```

Ожидается `uploadSessionId`, `upload.url`, `upload.fields` (в полях есть `policy`,
`x-amz-signature`, `Content-Type`), `expiresAt`, `maxSizeBytes`.

### 3. Отправить multipart-форму в MinIO

```powershell
$form = @()
foreach ($name in $upload.upload.fields.Keys) {
    $form += @('-F', "$name=$($upload.upload.fields[$name])")
}
$form += @('-F', "file=@$path;type=$contentType")

curl.exe -s -o NUL -w "%{http_code}" -X POST $upload.upload.url @form
```

Ожидается `204` (или `201`). `-F` с файлом должен идти последним; все поля формы — до него.
Если размер не совпал с заявленным, будет `403`.

### 4. Подтвердить загрузку

```powershell
$confirm = curl.exe -s -X POST `
  "http://localhost:5233/api/files/api/v1/uploads/$($upload.uploadSessionId)/confirm" `
  -H "Cookie: $cookie" | ConvertFrom-Json

$confirm | Format-List
```

Ожидается `status = Available`, `attachmentId`, `checksumSha256`.

### 5. Получить ссылку на просмотр и скачать

```powershell
$view = curl.exe -s `
  "http://localhost:5233/api/files/api/v1/attachments/$($confirm.attachmentId)/url" `
  -H "Cookie: $cookie" | ConvertFrom-Json

curl.exe -s -o "$PWD\downloaded.jpg" $view.url

Get-FileHash $path, "$PWD\downloaded.jpg" -Algorithm SHA256 | Format-Table
```

Хеши должны совпасть. Для проверки «чужого файла» взять cookie другого жителя и запросить тот же
`attachmentId` — должен быть `404`.

### 6. Посмотреть данные

```powershell
$pg = (Get-Content deploy/.env | Where-Object { $_ -match '^FILESTORAGE_DB_PASSWORD=' }) `
  -replace '^FILESTORAGE_DB_PASSWORD=', ''

docker exec -e PGPASSWORD=$pg cs-postgres-filestorage `
  psql -U filestorage_service -d filestorage_db `
  -c "select id, status, content_type, size_bytes, checksum_sha256 from attachment;" `
  -c "select event_type, aggregate_type, aggregate_id, published_at from outbox;"
```

- MinIO console: `http://localhost:9001`, креды из `deploy/.env`.
- События: Kafka UI под профилем `tools` (`http://localhost:8090`), топик `attachment.events`.

### 7. Проверить квоту и очистку

- 10 активных сессий: создать 10 сессий и не подтверждать их; 11-й `POST /uploads` вернёт `409`
  с `problem+json`. Сотрудник с ролью `Dispatcher` этого ограничения не получит.
- 100 МиБ подтверждённых вложений: считается сумма `size_bytes` вложений в статусе `Available`;
  при превышении новый `POST /uploads` вернёт `409`.
- Очистка: не подтверждать сессию; через `CleanupGracePeriod + CleanupInterval` (10 + 5 минут)
  объект исчезнет из MinIO, а сессия станет `Expired`. В логах сервиса будет строка
  «Очистка загрузок: закрыто …».

## CORS

Браузер грузит и скачивает файлы **напрямую из MinIO**, поэтому preflight идёт на `localhost:9000`.
В compose задаётся:

```yaml
MINIO_API_CORS_ALLOW_ORIGIN: ${MINIO_API_CORS_ALLOW_ORIGIN:-*}
```

Для локальной разработки допустим `*`; на стенде укажите конкретный origin клиента, иначе
загрузка из браузера упрётся в CORS.

Проверка preflight:

```powershell
curl.exe -s -D - -o NUL -X OPTIONS "http://localhost:9000/attachments/probe.jpg" `
  -H "Origin: http://localhost:5173" `
  -H "Access-Control-Request-Method: POST"
```

В ответе должен быть `Access-Control-Allow-Origin`.

Проверка конфигурации compose:

```powershell
docker compose -f deploy/docker-compose.yml config -q
```

## Тесты

```powershell
# Домен и контракты
dotnet test tests/Domain.Tests --filter "FullyQualifiedName~Files"
dotnet test tests/Contract.Tests --filter "FullyQualifiedName~AttachmentUploaded"

# Интеграционные: Testcontainers PostgreSQL + MinIO (образ elestio/minio:latest)
dotnet test tests/Integration.Tests --filter "FullyQualifiedName~Files"
```

Проверяются: выдача POST-политики и реальная multipart-загрузка, отказ MinIO при неверном размере
или типе, confirm с checksum, идемпотентность, истечение сессии, права владельца/сотрудника/чужого
жителя, приватность бакета, сквозной `correlationId`, квоты жителя и очистка незавершённых загрузок.

## Ограничения (MVP)

- **STUB-06**: Incident не проверяет `attachmentId` при создании обращения.
- **STUB-28**: вложение не привязано к инциденту/наряду; любой сотрудник видит любое доступное вложение.
- **STUB-29**: POST-форма действует до истечения, поэтому до 15 минут после confirm её можно
  отправить повторно и перезаписать объект — checksum в БД разойдётся с содержимым.
- **STUB-30**: очистка незавершённых сессий и объектов реализована; нет антивируса, журнала
  выдач, таблиц `ATTACHMENT_SCAN`/`ATTACHMENT_ORPHAN_CANDIDATE` и TTL-политики MinIO (X-05).
- **STUB-31**: квоты (10 сессий, 100 МиБ) применяются только к жителям; число загрузок сотрудников
  не ограничено — принято для MVP.
- `tenantId` не заполняется (один город), см. решение по X-11.
- Политика POST фиксирует точный размер и MIME-тип; невалидный файл отклоняет MinIO, confirm
  дополнительно проверяет объект.
