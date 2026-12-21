# API ContractorSystem — справочник эндпоинтов

Документ описывает HTTP-, gRPC- и SignalR-интерфейсы системы: внешние эндпоинты через
API Gateway, внутренние методы NSI, служебные health/OpenAPI и dev-only инструменты.

## Общие правила

- **Внешняя точка входа:** API Gateway `http://localhost:5233`. Клиентское приложение
  (Blazor WASM) и все `/api/**`-запросы идут через него.
- **Аутентификация:** BFF-cookie шлюза (`Gateway.Auth`, HttpOnly); токенов в браузере нет.
  Шлюз сам добавляет `Authorization: Bearer` при проксировании во внутренние сервисы.
- **Роли:** `Resident`, `Dispatcher`, `Worker`, `Foreman`, `CityAdmin`.
  Политики шлюза: `AuthenticatedUser` — любой вошедший; `ContractorStaff` — `Dispatcher`,
  `Worker`, `Foreman`; `CityStaff` — `CityAdmin`. Окончательная проверка прав — в сервисе.
- **Формат ошибок:** `application/problem+json` (`title`, `status`, `detail`,
  `extensions.correlationId`); типовые коды: `400` — валидация, `401` — нет сессии/токена,
  `403` — нет роли/чужая организация, `404` — не найдено, `409` — конфликт состояния,
  `422` — бизнес-валидация.
- **Пагинация списков:** `page` (с 1), `pageSize` (1..100, по умолчанию 20), опциональные
  `sort`/`order`; ответ `{items, page, pageSize, totalCount, totalPages}`. Запрос вне
  диапазона возвращает пустой `items`. Исключение — Audit: cursor-пагинация.
- **Время и идентификаторы:** `DateTimeOffset` в ISO 8601 (UTC), новые id — UUID v7.
- **Пути через шлюз:** к пути сервиса добавляется префикс маршрута шлюза:
  Incident `/api/incident/**`, Dispatch `/api/dispatch/**`, NSI `/api/nsi/**`,
  File Storage `/api/files/**`, Audit `/api/audit/**`, Notify `/api/notify/**`,
  Billing `/api/billing/**`. В таблицах ниже указан путь через шлюз; прямой адрес
  сервиса получается отбрасыванием префикса шлюза.

### Сервисы и порты (локально)

| Компонент | Прямой адрес | Назначение |
|---|---|---|
| API Gateway + Web | `http://localhost:5233` | вход, cookie-сессия, YARP, статика Blazor WASM |
| Incident Service | `http://localhost:5001` | обращения, инциденты, решения жителя |
| Dispatch Service | `http://localhost:5234` | наряды, назначения, SLA, ручной разбор |
| NSI Service | HTTP `http://localhost:5235`, gRPC `http://localhost:5236` | справочники и снимки |
| File Storage Service | `http://localhost:5105` | загрузка и просмотр вложений (MinIO) |
| Audit Service | `http://localhost:5108` | журнал событий (ClickHouse) |
| Notify Service | `http://localhost:5106` | SignalR-сигналы об изменениях |
| Billing Service | `http://localhost:5104` | заготовка (только `/health`) |
| Dev-консоль Client | `http://localhost:5107`, через шлюз `/manual/` | dev-only ручной тест API |

### Маршруты API Gateway (YARP)

| Префикс шлюза | Куда проксируется | Политика |
|---|---|---|
| `/api/incident/{**catch-all}` | Incident `/` | `AuthenticatedUser` |
| `/api/dispatch/api/v1/city/{**catch-all}` | Dispatch `/api/v1/city/{**catch-all}` | `CityStaff` |
| `/api/dispatch/{**catch-all}` | Dispatch `/` | `ContractorStaff` |
| `/api/nsi/api/v1/catalog/Categories/snapshot` | NSI `/api/v1/catalog/Categories/snapshot` | `AuthenticatedUser` |
| `/api/nsi/api/v1/catalog/Facilities/snapshot` | NSI `/api/v1/catalog/Facilities/snapshot` | `AuthenticatedUser` |
| `/api/nsi/{**catch-all}` | NSI `/` | `CityStaff` |
| `/api/billing/{**catch-all}` | Billing `/` | `CityStaff` |
| `/api/audit/{**catch-all}` | Audit `/` | `CityStaff` |
| `/api/files/{**catch-all}` | File Storage `/` | `AuthenticatedUser` |
| `/api/notify/{**catch-all}` | Notify `/` | `AuthenticatedUser` |
| `/manual/{**catch-all}` (Development) | Client `/` | без политики (dev) |
## API Gateway

| Метод | Путь через шлюз | Доступ | Описание |
|---|---|---|---|
| GET | `/login?returnUrl=/path` | публичный | Запускает вход через Keycloak (OIDC). `returnUrl` принимается только локальный (`/...`, без `//`); если уже вошёл — редирект на него. |
| GET | `/logout` | публичный | Завершает cookie-сессию шлюза и сессию Keycloak. |
| GET | `/api/auth/me` | публичный | 200 `{username, roles, employeeId, organizationId, residentId}` для вошедшего; анониму — 401 `problem+json`. `residentId` для `Resident` пока берётся из `sub` (STUB-34). |
| GET | `/health` | публичный | Health-проверка шлюза. |
| POST | `/manual-auth/login` | dev-only | Только Development + `ManualTest:Enabled`. Тело `{username, password}`; direct grant через `contractor-cli`; ставит cookie шлюза и возвращает данные пользователя. |
| POST | `/manual-auth/logout` | dev-only | Выход из ручной сессии, 204. |
| GET | `/manual-auth/me` | dev-only | Текущий пользователь ручной сессии или 401. |
| ANY | `/api/{**path}` | публичный | Fallback неизвестных API-путей: 401 анониму, 404 `problem+json` вошедшему. |
| GET | любой не-API путь | публичный | Статика Blazor WASM (`index.html`, `_framework`, ассеты) и SPA-fallback; для не-API статики `Cache-Control: no-cache`. |

## Incident Service

Прямой сервис — `http://localhost:5001`; через шлюз — префикс `/api/incident`.

| Метод | Путь через шлюз | Роли | Описание |
|---|---|---|---|
| POST | `/api/incident/api/v1/reports` | `Resident` | Регистрирует обращение и инцидент. Обязателен заголовок `Idempotency-Key` (повтор с тем же ключом возвращает 200 и прежний результат, нового инцидента не создаёт). Тело: `categoryCode` (≤64), `description` (10..4000), `addressText?` (≤500), `latitude` (-90..90), `longitude` (-180..180), `assetKindCode?` (≤64), `attachmentIds` (≤20). Ответ 201/200: `{reportId, incidentId, status, registeredAt}`. |
| POST | `/api/incident/api/v1/reports/category-suggestions` | `Resident` | Необязательная AI-подсказка одной категории по описанию. Тело: `description` (10..4000), `assetKindCode?` (≤64). Ответ 200: `{suggestion: {categoryCode, categoryName, reason} | null}`; `reason` — plain text до 150 символов. До 5 запросов на жителя в минуту (429); при отключённой или недоступной модели — 503. Не создаёт обращение и не публикует события. |
| GET | `/api/incident/api/v1/reports` | `Resident` | Список обращений текущего жителя. Query: `incidentStatus?`, `page?`, `pageSize?`; постранично. |
| GET | `/api/incident/api/v1/reports/{reportId}` | `Resident` (владелец), `CityAdmin` | Карточка обращения: категория, описание, адрес, координаты, вид объекта, `attachmentIds`, статус, карточка инцидента (статус, причина закрытия и комментарий к ней `closeComment`, даты, текущее окно подтверждения, история решений). Чужое обращение — 404. |
| GET | `/api/incident/api/v1/me/incidents` | `Resident` | Список инцидентов текущего жителя. Query: `status?`, `windowStatus?`, `categoryCode?`, `page?`, `pageSize?`. |
| GET | `/api/incident/api/v1/city/incidents` | `CityAdmin` | Список всех инцидентов города. Query: `status?`, `windowStatus?`, `categoryCode?`, `residentId?`, `page?`, `pageSize?`. |
| GET | `/api/incident/api/v1/incidents/{incidentId}` | `Resident` (владелец), `CityAdmin` | Карточка инцидента: описание и вложения обращения, категория, адрес, координаты, вид объекта, статус, `closeReason` и `closeComment`, окно подтверждения и решения жителя. |
| GET | `/api/incident/api/v1/incidents/{incidentId}/resolution` | `Resident` (владелец), `CityAdmin` | Краткое состояние результата для решения жителя: статус, причина закрытия, окно подтверждения, решения. |
| POST | `/api/incident/api/v1/incidents/{incidentId}/confirm` | `Resident` | Подтверждает устранение (тела нет): окно `Open` → `Confirmed`, инцидент `Closed/ResidentConfirmed`, публикуется `IncidentClosed`. 200 — результат решения; 404 — инцидент не найден; 409 — окно закрыто/истекло/инцидент не ожидает решения. |
| POST | `/api/incident/api/v1/incidents/{incidentId}/reject` | `Resident` | Заявляет претензию. Тело `{comment}` (обязательный, 1..2000 символов). Окно `Rejected`, инцидент возвращается в `InProgress`, публикуется `ResidentDecisionReceived`; Dispatch создаёт новый наряд или привязывает к дубликату (C-05). 200 — результат; 400/404/409 — ошибки валидации/окна. |

## Dispatch Service

Прямой сервис — `http://localhost:5234`; через шлюз — префикс `/api/dispatch`
(городские эндпоинты `/api/dispatch/api/v1/city/**` имеют отдельный маршрут `CityStaff`).

### Чтение очередей и карточек

Общие query-параметры списков нарядов (`WorkOrderListRequest`): `scope` (`Active` по
умолчанию, `Acceptance`, `History`, `All`), `status` (можно повторять: `Assigned`,
`Accepted`, `InProgress`, `CompletionReview`, `Resolved`, `Closed`, `ManualReview`),
`categoryCode`, `cityCode`, `overdue` (`true|false`), `assignmentState`
(`Unassigned|Assigned|Completed`), `workerId`, `teamId`, `completionStatus`
(`Submitted|Accepted|Rejected`), `createdFrom`, `createdTo`, `search` (≤200),
`contractorId` (только CityAdmin), `page`, `pageSize`, `sort` (`ReactionDeadline`,
`ResolutionDeadline`, `UpdatedAt`, `CreatedAt`, `ClosedAt`), `order` (`Asc|Desc`).
Недоступные роли фильтры отклоняются с 400.

| Метод | Путь через шлюз | Роли | Описание |
|---|---|---|---|
| GET | `/api/dispatch/api/v1/assignment-options` | `Dispatcher` | Доступные для назначения активные исполнители и бригады своей организации: `{workers:[{id, displayName, role, canBeLead}], teams:[{id, name, foremanWorkerId, foremanDisplayName, members:[{workerId, displayName, role, canBeLead}]}]}`. |
| GET | `/api/dispatch/api/v1/work-orders` | `Dispatcher` | Очередь нарядов своей организации. Поддерживает общие фильтры; `Acceptance` — наряды в `Assigned`. Элемент `WorkOrderListItem`: категория, адрес, статус, SLA, назначение (включая `teamName` и `workerNames`), последний отчёт, `isResidentComplaint`, `manualReviewReason`, `closeReason` и др. |
| GET | `/api/dispatch/api/v1/work-orders/summary` | `Dispatcher` | Счётчики вкладок своей организации: `{active, acceptance, history, all}`. |
| GET | `/api/dispatch/api/v1/me/work-orders` | `Worker`, `Foreman` | Собственные задачи: только активные/завершённые назначения сотрудника. Разрешены `scope=Active/History` (по умолчанию `Active`), `status`, `categoryCode`, `overdue`, `search`, `createdFrom/To`, `sort`, `order`, `page`, `pageSize`; фильтры назначения/организации запрещены. Элемент `MyWorkOrderListItem` содержит `myRole`, `teamId`, SLA и статус последнего отчёта. |
| GET | `/api/dispatch/api/v1/work-orders/{workOrderId}` | `Dispatcher` (своя орг.), `Worker`/`Foreman` (назначен) | Полная карточка `WorkOrderView`: снимок категории/адреса/координат, SLA (текущий интервал и история), назначения (текущее и история), отчёты (последний и история с ФИО), претензия жителя, `contractorName`, `routedFacilityId` (объект, выбранный маршрутизатором; `null` для зоны/ручного разбора), причины отклонения/ручного разбора/закрытия. `CityAdmin` получает ту же карточку через городской путь `/api/dispatch/api/v1/city/work-orders/{workOrderId}` (сервисный endpoint также допускает CityAdmin, но общий маршрут `/api/dispatch/**` в шлюзе закрыт ролью `ContractorStaff`). |

### Команды диспетчера (своя организация)

Все эндпоинты ниже требуют роль `Dispatcher` и принадлежность наряда организации из токена;
ответы команд компактные (ADR-022), после действия клиент перечитывает карточку.

| Метод | Путь через шлюз | Тело / описание |
|---|---|---|
| POST | `/api/dispatch/api/v1/work-orders/{workOrderId}/accept` | Без тела. `Assigned` → `Accepted`; повторный accept идемпотентен; SLA не сбрасывается. Возвращает состояние наряда (`WorkOrderStateResult`). |
| POST | `/api/dispatch/api/v1/work-orders/{workOrderId}/reject` | `{reason}` (обязательно, ≤2000). Отказ организации: `Assigned` → `ManualReview`, SLA останавливается (`ManualReview`), создаётся запись ручного разбора (`ContractorRejected` или `ResidentDispute` для наряда по претензии). |
| POST | `/api/dispatch/api/v1/work-orders/{workOrderId}/assignments/worker` | `{workerId}`. Назначение одного исполнителя в `Accepted`/`InProgress`. |
| POST | `/api/dispatch/api/v1/work-orders/{workOrderId}/assignments/team-members` | `{teamId, workerIds:[...], leadWorkerId}`. Часть бригады с главным; главный должен входить в `workerIds` и иметь `CanBeLead`. |
| POST | `/api/dispatch/api/v1/work-orders/{workOrderId}/assignments/whole-crew` | `{teamId}`. Вся активная бригада с активным штатным бригадиром. |
| POST | `/api/dispatch/api/v1/work-orders/{workOrderId}/assignments/reassign/worker` | `{workerId}`. Переназначение одного исполнителя (старое назначение замещается/отменяется). |
| POST | `/api/dispatch/api/v1/work-orders/{workOrderId}/assignments/reassign/team-members` | `{teamId, workerIds:[...], leadWorkerId}`. Переназначение части бригады. |
| POST | `/api/dispatch/api/v1/work-orders/{workOrderId}/assignments/reassign/whole-crew` | `{teamId}`. Переназначение всей бригады. |
| POST | `/api/dispatch/api/v1/work-orders/{workOrderId}/completions/{completionId}/accept` | Без тела. Приёмка последнего отправленного отчёта: наряд `Closed/Resolved`, назначение `Completed`, SLA останавливается, публикуется `WorkOrderClosed` (окно подтверждения открывается Incident Service). |
| POST | `/api/dispatch/api/v1/work-orders/{workOrderId}/completions/{completionId}/reject` | `{comment}` (обязательный, ≤2000). Отклонение отчёта: отчёт `Rejected`, наряд возвращается в `InProgress`, SLA продолжает идти; публикуется `WorkCompletionRejected`. |

### Команды исполнителя и бригадира

| Метод | Путь через шлюз | Роли | Описание |
|---|---|---|---|
| POST | `/api/dispatch/api/v1/work-orders/{workOrderId}/start` | `Worker`, `Foreman` (назначен на активное назначение) | Начинает работы: `Accepted` → `InProgress`; повтор в `InProgress` идемпотентен. Публикуется `WorkStarted`. |
| POST | `/api/dispatch/api/v1/work-orders/{workOrderId}/completions` | `Worker`, `Foreman` (главный/бригадир или единственный исполнитель) | Отправляет отчёт из `InProgress`: тело `{attachmentIds:[guid...], note?}`. Вложений обязательно **от 1 до 20** (уникальные, не пустые), `note` ≤2000. Наряд → `CompletionReview`, публикуется `WorkCompletionSubmitted`; 422 — валидация (в том числе пустой список вложений), 403 — не назначен/не имеет права отправлять, 409 — неверное состояние/другой отчёт на проверке. |

### Городские эндпоинты (CityAdmin)

Через шлюз доступны по отдельному маршруту `api-dispatch-city` (`CityStaff` = `CityAdmin`),
прямой путь в Dispatch — `/api/v1/city/**`.

| Метод | Путь через шлюз | Описание |
|---|---|---|
| GET | `/api/dispatch/api/v1/city/work-orders` | Все наряды всех организаций. Поддерживает общие фильтры списка; разрешён `contractorId`, `scope=Active/History/All` (без `Acceptance`). Возвращает постраничный `WorkOrderListItem`. |
| GET | `/api/dispatch/api/v1/city/work-orders/{workOrderId}` | Полная карточка `WorkOrderView` любого наряда (включая `ManualReview` без организации). |
| GET | `/api/dispatch/api/v1/city/manual-reviews` | Очередь ручных разборов. Query: `status` (`Open` по умолчанию / `Decided`), `kind` (`ContractorRejected/ResidentDispute/Other`), `page`, `pageSize`. Элемент: `{id, workOrderId, incidentId, kind, status, reason, categoryCode, addressText, contractorId, createdAt, decision?, decidedAt?}`. |
| GET | `/api/dispatch/api/v1/city/manual-reviews/{manualReviewId}` | Карточка разбора: причина, `residentComment`, категория/адрес, `contractorId`, `incidentIds`, `allowedDecisions`, состояние, решение (`decision`, `decisionReason`, `newContractorId`, `resultWorkOrderId`, `decidedBy`, `decidedAt`). |
| POST | `/api/dispatch/api/v1/city/manual-reviews/{manualReviewId}/decide` | Тело `{decision, reason, newContractorId?}`. `decision`: `Rework/ConfirmCompletion/ReassignContractor/CancelIncident`; `reason` обязателен (1..2000); `newContractorId` обязателен только для `ReassignContractor` и должен быть активной организацией с правом получать наряды (проверка по проекции NSI). Ответ 200: `{manualReviewId, status, decision, resultWorkOrderId, decidedAt}`; 400 — недопустимое решение/параметры; 404; 409 — уже решено/состояние изменилось. |

Матрица решений по виду разбора:

| Вид разбора | Допустимые решения | Последствие |
|---|---|---|
| `ContractorRejected`, `Other` | `ReassignContractor`, `CancelIncident` | `ReassignContractor`: старый наряд `Closed/Reassigned`, новый наряд другой организации с новым SLA; `CancelIncident`: старый наряд `Closed/Cancelled`, инциденты закрываются `AdminDecision`. |
| `ResidentDispute` | `Rework`, `ConfirmCompletion`, `ReassignContractor`, `CancelIncident` | `Rework`: тот же наряд возвращается в `Assigned` с новым интервалом SLA; `ReassignContractor`: новый наряд другой организации; `ConfirmCompletion`/`CancelIncident`: наряд `Cancelled`, инциденты `Closed/AdminDecision`. |

Повтор того же решения по уже закрытому разбору идемпотентен; другое решение — 409.

## File Storage Service

Прямой сервис — `http://localhost:5105`; через шлюз — префикс `/api/files`.
Загрузка трёхшаговая: создать сессию → загрузить файл напрямую в MinIO по подписанной
форме → подтвердить загрузку.

| Метод | Путь через шлюз | Роли | Описание |
|---|---|---|---|
| POST | `/api/files/api/v1/uploads` | `AuthenticatedUser` | Создаёт сессию загрузки. Тело `{kind, contentType, sizeBytes}`: `kind` — `ReportPhoto/ActPhoto/ActDocument/Other`; `contentType` — `image/jpeg, image/png, application/pdf`; `sizeBytes` > 0. Ответ 201: `{uploadSessionId, upload:{url, fields}, expiresAt, maxSizeBytes}`. Клиент отправляет `multipart/form-data` POST на `upload.url` с полями `fields` и файлом в поле `file`. Для жителей действуют квоты (10 активных сессий / 100 МиБ подтверждённых), превышение — 409 (STUB-31); 400 — некорректные параметры. |
| POST | `/api/files/api/v1/uploads/{uploadSessionId}/confirm` | `AuthenticatedUser` | Подтверждает загрузку (тела нет): проверяет наличие объекта в MinIO, размер/тип/checksum, переводит сессию в доступное вложение. Ответ 200: `{attachmentId, status, contentType, sizeBytes, checksumSha256, uploadedAt}`. 404 — сессия не найдена; 409 — файл не загружен; 410 — срок ссылки истёк; 422 — несовпадение/ошибка проверки. |
| GET | `/api/files/api/v1/attachments/{attachmentId}/url` | `AuthenticatedUser` | Возвращает временную подписанную ссылку на просмотр/скачивание вложения с проверкой прав. Ответ 200: `{attachmentId, url, expiresAt}`; 404 — вложение не найдено (STUB-28 — права владелец или сотрудник). |

## NSI Service

Прямой HTTP — `http://localhost:5235`, gRPC — `http://localhost:5236`; через шлюз —
префикс `/api/nsi`. Поддерживаемые scope: `Cities`, `CoverageAreas`, `Organizations`,
`Categories`, `Facilities`, `Employees`, `Teams`, `SLARules`.

| Метод | Путь через шлюз | Роли | Описание |
|---|---|---|---|
| GET | `/api/nsi/api/v1/catalog/{scope}/snapshot?version=` | `AuthenticatedUser` для `Categories`/`Facilities`; `CityAdmin` для остальных (через `/api/nsi/**` с политикой `CityStaff`) | Снимок справочника. Без `version` — последняя опубликованная версия; `version` должен совпадать с последней (иначе 409). Ответ: `{scope, catalogVersion, checksum, publishedAt, ...items}`. 400 — scope не поддерживается; 404 — справочник ещё не публиковался. |
| POST | `/api/nsi/api/v1/catalog/{scope}/publish` | `CityAdmin` | Публикует новую версию справочника и пишет событие `CatalogVersionPublished` в Outbox. Ответ 201: `{scope, catalogVersion, checksum, publishedAt, itemCount}`; 400 — scope не поддерживается; 409 — конфликт версий. |

Геометрия справочников передаётся в снимках в формате **base64 EWKB**: `cities[].boundaryWkb`
(граница города), `streets[].centerlineWkb` (осевая линия улицы), `facilities[].geometryWkb`
(`Point`, `LineString`, `MultiLineString`, `Polygon`, `MultiPolygon`, SRID 4326).
В `facilities[]` также передаются представительная точка `latitude`/`longitude`
(`ST_PointOnSurface`) и атрибуты `description`, `lengthMeters`, `areaSqm`, `floors`, `yearBuilt`.
Снимок `CoverageAreas` содержит `coverageAreas[]`: `{id, cityCode, organizationId, name,
shapeWkb, priority, coversAllCategories, categories, validFrom, validTo}`; геометрия зоны —
`Polygon`/`MultiPolygon`, меньшее `priority` важнее при пересечении.
После изменения формата снимка требуется перепубликация всех scope: контрольная сумма
считается по содержимому снимка.

### Внутренний gRPC NSI (`nsi.v1.CatalogService`)

gRPC слушает `http://localhost:5236` и не проксируется шлюзом; используется Dispatch и
Incident для синхронизации проекций (контракт — `src/Contracts/Contracts.Nsi/Protos/catalog.proto`).

| RPC | Запрос | Ответ | Описание |
|---|---|---|---|
| `GetVersion` | `VersionRequest{scope}` | `VersionReply{scope, catalog_version, checksum, published_at}` | Версия справочника без выгрузки данных (bootstrap/reconcile). |
| `GetSnapshot` | `SnapshotRequest{scope, catalog_version}` (`0` — последняя) | stream `SnapshotBatch` | Потоковый снимок справочника: партии с `total_rows`, `batch_rows`, `last` и одним из наборов (`cities`, `organizations`, `categories`, `asset_kinds`, `streets`, `facilities`, `addresses`, `responsibilities`, `employees`, `teams`, `team_members`, `sla_rules`, `organization_types`). В `City`/`Street`/`Facility` геометрия передаётся в полях `boundary_wkb`/`centerline_wkb`/`shape_wkb` (base64 EWKB), у `Facility` также `description`, `length_meters`, `area_sqm`, `floors`, `year_built`. |

## Audit Service

Прямой сервис — `http://localhost:5108`, внутренний endpoint — `GET /events`; через шлюз —
`GET /api/audit/events` (маршрут `CityStaff` = `CityAdmin`; сервис также проверяет роль
`CityAdmin`).

| Метод | Путь через шлюз | Роли | Описание |
|---|---|---|---|
| GET | `/api/audit/events` | `CityAdmin` | История событий агрегата из ClickHouse. Query: `aggregateType` (обязателен, ≤128), `aggregateId` (обязателен, ≤1024), `limit` (1..1000, по умолчанию 100), `cursor` (base64url-курсор из предыдущего ответа). Ответ: `{events:[...], nextCursor?}` — исходные JSON-конверты событий и курсор следующей страницы. 400 — некорректные параметры/курсор; 409 — конфликт целостности (одинаковый `eventId` с разным содержимым); 503 — ClickHouse недоступен. |
| GET | `/health`, `/health/live` (прямой сервис) | — | Проверка зависимостей Audit (`/health`) и liveness без проверок (`/health/live`). |

## Notify Service

Прямой сервис — `http://localhost:5106`; через шлюз — префикс `/api/notify`.
В MVP Notify не хранит уведомления и не отправляет email: сервис читает события Kafka
(`incident.events`, `work-order.events`, группа `notify-consumer`) и рассылает
SignalR-сигналы об изменении данных.

| Метод/протокол | Путь через шлюз | Доступ | Описание |
|---|---|---|---|
| SignalR | `/api/notify/hub` (проксируется в `/hub`) | `AuthenticatedUser` | SignalR-хаб. Стандартный negotiate: `POST /api/notify/hub/negotiate?negotiateVersion=1`; далее WebSocket/SSE/long-polling. Аутентификация — cookie-сессия шлюза (шлюз подставляет Bearer). При подключении соединение добавляется в группы по claims: `user:{id}` (`employeeId` для сотрудника, `residentId`/`sub` для жителя), `role:{role}`, `org:{organizationId}:dispatcher`, `org:{organizationId}:worker`. |
| Метод хаба (server → client) | `EntityChanged` | — | Единственное сообщение хаба: `{type, entityId, relatedId}` — тип события-источника и идентификаторы агрегатов. Клиент тихо перечитывает открытый экран; polling 15 с остаётся фолбэком. |
| GET | `/health` (прямой сервис) | — | Health-проверка Notify. |

Маршрутизация событий в группы (упрощённо; связи `incident → resident`, `workOrder → contractor/workers`
накапливаются в памяти по событиям):

| Событие | Основные получатели сигнала |
|---|---|
| `IncidentCreated`, `IncidentRejected` | житель (`user:{residentId}`) |
| `ResidentDecisionReceived` | житель и `role:Dispatcher` |
| `IncidentClosed` | житель соответствующего инцидента |
| `WorkOrderAssigned` | диспетчеры организации (`org:{contractorId}:dispatcher`) и житель инцидента |
| `WorkOrderAccepted`, `SlaViolationDetected` | диспетчеры организации |
| `WorkOrderRejectedByContractor` | диспетчеры организации и `role:CityAdmin` |
| `WorkOrderAssignedToWorker`, `WorkOrderAssignedToTeamMembers`, `WorkOrderAssignedToWholeCrew` | диспетчеры организации + назначенные исполнители (`user:{workerId}`) |
| `WorkOrderWorkersReassigned` | диспетчеры и исполнители организации + участники |
| `WorkStarted` | диспетчеры организации, житель, участники |
| `WorkCompletionSubmitted` | диспетчеры организации, отправитель |
| `WorkCompletionRejected` | исполнители организации и назначенные исполнители |
| `WorkOrderClosed` | диспетчеры/исполнители организации и жители связанных инцидентов |
| `ManualReviewOpened` | диспетчеры организации и `role:CityAdmin` |
| `ManualReviewDecisionRecorded` | диспетчеры старой и новой организации, исполнители старой организации, `role:CityAdmin`, решивший, жители затронутых инцидентов |

## Billing Service

Прямой сервис — `http://localhost:5104`; через шлюз — префикс `/api/billing` (политика
`CityStaff`). Сервис пока является заготовкой: бизнес-эндпоинтов нет.

| Метод | Путь | Доступ | Описание |
|---|---|---|---|
| GET | `/health` (прямой сервис) | — | Health-проверка заготовки Billing. |

## Dev-консоль Client

Не production UI и не часть публичного API. Запускается только для ручной проверки.

| Метод | Путь | Описание |
|---|---|---|
| GET | `/manual/` (через шлюз, только Development) | Статическая dev-консоль ручного теста API; проксируется на `http://localhost:5107`. |
| GET | `/health` (прямой сервис `http://localhost:5107`) | Health-проверка dev-консоли. |

## Служебные эндпоинты и OpenAPI

- **Health напрямую у сервисов:** `GET /health` у Gateway (`5233`), Incident (`5001`),
  Dispatch (`5234`), NSI (`5235`), File Storage (`5105`), Notify (`5106`), Billing (`5104`),
  Client (`5107`); у Audit дополнительно `GET /health/live` (`5108`).
- **OpenAPI в Development:** сервисы Incident, Dispatch, NSI, File Storage, Audit, Notify
  и Billing регистрируют `AddOpenApi`/`MapOpenApi` (стандартный документ OpenAPI, например
  `/openapi/v1.json`); это служебный интерфейс разработки, не заменяющий этот справочник.
- **Асинхронные интеграции Kafka** (не HTTP-эндпоинты): `incident.events`, `work-order.events`,
  `billing.events`, `attachment.events`, `notification.events`, `nsi.catalog.events`; ключ
  партиционирования — `aggregateId`. Audit читает все топики собственной группой
  `audit-consumer`; Notify читает `incident.events` и `work-order.events` группой
  `notify-consumer`. Полный каталог событий — `docs/events/catalog.md`.

## Типовые ошибки и семантика

- `400 Bad Request` — неверные query/тело, неизвестный scope/статус, превышение лимитов.
- `401 Unauthorized` — нет сессии шлюза или невалидный JWT; для `/api/**` возвращается
  `problem+json`, а не HTML-редирект.
- `403 Forbidden` — роль не подходит, чужая организация/чужой объект (например, наряд
  другой УК или обращение другого жителя скрывается как 404/403 по правилам сервиса).
- `404 Not Found` — объект не найден/не существует (в том числе чужие объекты там, где
  сервис скрывает факт существования).
- `409 Conflict` — состояние уже изменилось, повторное/устаревшее действие, конфликт
  версии справочника, конфликт идемпотентности/конкурентности.
- `422 Unprocessable Entity` — бизнес-валидация: например, отчёт без вложений, слишком
  длинный комментарий, несовпадение типа/размера файла.
- `503 Service Unavailable` — недоступна зависимость (например, ClickHouse у Audit).
