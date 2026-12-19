# Каталог событий

Версия 1.2 · 2026-12-05

## Топики

| Топик | Владелец | Ключ партиционирования |
|---|---|---|
| `incident.events` | Incident Service | `incidentId` |
| `work-order.events` | Dispatch Service | `workOrderId` |
| `billing.events` | Billing Service | `penaltyId` |
| `attachment.events` | File Storage Service | `attachmentId` |
| `notification.events` | Notify Service | `notificationId` |
| `nsi.catalog.events` | NSI Service | `scope` |

Колонка «Ключ» — преобладающий ключ топика. Точный ключ конкретного события указан в его разделе
ниже: например, `ReportCreated` и `IncidentRejected` ключуются по `reportId`, а не по `incidentId`.
Ключ задаётся на каждое сообщение, а не на топик.

## Служебные топики

Куда попадают события, которые не удалось опубликовать за отведённое число попыток.
DLQ-топики создаёт тот же init-контейнер, что и основные: список читается из этой таблицы.
Сообщения в DLQ разбираются вручную и не блокируют очередь публикатора.

| Топик | Владелец | Ключ партиционирования |
|---|---|---|
| `incident.events.dlq` | Incident Service | `aggregateId` |
| `work-order.events.dlq` | Dispatch Service | `aggregateId` |
| `billing.events.dlq` | Billing Service | `aggregateId` |
| `attachment.events.dlq` | File Storage Service | `aggregateId` |
| `notification.events.dlq` | Notify Service | `aggregateId` |
| `nsi.catalog.events.dlq` | NSI Service | `aggregateId` |
| `outbox.dlq` | публикующий сервис | `aggregateId` |

События в DLQ сохраняют исходный конверт в значении и несут заголовки `eventId`, `eventType`,
`originalTopic` и `failure`. `outbox.dlq` — резервный топик для событий, у которых не удалось
определить топик по имени события.

## Конверт события

| Поле | Описание |
|---|---|
| `eventId` | uuid, генерируется в Outbox при вставке, UNIQUE |
| `eventType` | string, имя события из каталога |
| `eventVersion` | int, версия контракта, начинается с 1 |
| `occurredAt` | timestamp, бизнес-время события |
| `correlationId` | uuid, сквозная цепочка обработки |
| `causationId` | uuid, eventId события-причины (для событий, порождённых другими событиями) |
| `actorId` | uuid, nullable для системных событий |
| `actorRole` | string, nullable |
| `tenantId` | uuid, nullable для общегородских событий |
| `payload` | jsonb, поля конкретного события |

## Incident Service

### `ReportCreated` (v1)

Обращение создано, ждёт валидации

**Топик:** `incident.events` · **Ключ:** `incidentId (reportId до создания инцидента)`

| Поле | Тип |
|---|---|
| `reportId` | uuid |
| `residentId` | uuid |
| `channel` | string: Portal | Admin | Hotline |
| `categoryCode` | string |
| `description` | string |
| `addressText` | string|null |
| `latitude` | numeric|null |
| `longitude` | numeric|null |
| `attachmentIds` | uuid[] |
| `createdAt` | timestamp |

**Потребители:**
- Dispatch Service — для проекции обращений, если требуется
- Notify Service — уведомление о приёме

**Когда публикуется:** COMMIT транзакции создания Report

**Замечания:** Если Report и Incident создаются в одной транзакции, событие может не публиковаться отдельно — тогда поле reportId присутствует в IncidentCreated

### `IncidentCreated` (v1)

Инцидент зарегистрирован (статус Registered)

**Топик:** `incident.events` · **Ключ:** `incidentId`

| Поле | Тип |
|---|---|
| `incidentId` | uuid |
| `reportId` | uuid |
| `residentId` | uuid |
| `categoryCode` | string |
| `assetKindCode` | string|null — вид объекта, выбранный жителем (подсказка маршрутизатору) |
| `assetId` | uuid|null |
| `addressText` | string|null — адрес текстом, справочно |
| `latitude` | numeric |
| `longitude` | numeric |
| `registeredAt` | timestamp |
| `tenantId` | uuid (город) |
| `correlationId` | uuid |
| `attachmentIds` | uuid[] |

**Потребители:**
- Dispatch Service — маршрутизация: объект → зона → назначение
- Audit Service — журнал
- Notify Service — подтверждение жителю

**Когда публикуется:** COMMIT транзакции регистрации инцидента

**Замечания:** Главное событие для Dispatch. Дубликаты определяет Dispatch

### `IncidentRejected` (v1)

Обращение отклонено при валидации

**Топик:** `incident.events` · **Ключ:** `reportId`

| Поле | Тип |
|---|---|
| `reportId` | uuid |
| `residentId` | uuid |
| `reason` | string |
| `rejectedAt` | timestamp |

**Потребители:**
- Notify Service — уведомление жителю
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции отклонения

**Замечания:** Инцидент при этом не создаётся

### `IncidentStatusChanged` (v1)

Смена статуса инцидента

**Топик:** `incident.events` · **Ключ:** `incidentId`

| Поле | Тип |
|---|---|
| `incidentId` | uuid |
| `fromStatus` | string |
| `toStatus` | string |
| `changedBy` | uuid|null |
| `actorRole` | string|null |
| `reason` | string|null |
| `changedAt` | timestamp |

**Потребители:**
- Audit Service — история статусов

**Когда публикуется:** COMMIT транзакции смены статуса

**Замечания:** Заменил INCIDENT_STATUS_HISTORY; история переходов восстанавливается из аудита

### `ResidentDecisionReceived` (v1)

Житель выразил решение по результату работ

**Топик:** `incident.events` · **Ключ:** `incidentId`

| Поле | Тип |
|---|---|
| `incidentId` | uuid |
| `sourceWorkOrderId` | uuid — наряд, результат которого отклонён |
| `residentId` | uuid |
| `decision` | string: Rejected |
| `comment` | string|null |
| `decidedAt` | timestamp |

**Потребители:**
- Dispatch Service — сохранить претензию и сразу создать новый наряд исходной организации либо привязать инцидент к активному дубликату
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции претензии жителя

**Замечания:** Событие публикуется только для претензии. Подтверждение закрывает инцидент через `IncidentClosed(ResidentConfirmed)`. `sourceWorkOrderId` — наряд, результат которого отклонён. Новый наряд получает новый интервал SLA с нормативом последнего интервала исходного наряда; окно дубликатов считается относительно момента получения претензии.

### `IncidentClosed` (v1)

Инцидент закрыт

**Топик:** `incident.events` · **Ключ:** `incidentId`

| Поле | Тип |
|---|---|
| `incidentId` | uuid |
| `closeReason` | string: ResidentConfirmed | AutoTimeout | AdminDecision |
| `closedBy` | uuid|null |
| `closedAt` | timestamp |

**Потребители:**
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции закрытия

**Замечания:** `ResidentConfirmed` — житель подтвердил устранение (`closedBy = residentId`); `AutoTimeout` — окно 7 дней истекло без действий жителя (`closedBy = null`); `AdminDecision` — решение мэрии. Наряд к этому моменту уже закрыт, отдельного действия над ним нет.

## Dispatch Service

### `WorkOrderAssigned` (v1)

Наряд создан и назначен УК

**Топик:** `work-order.events` · **Ключ:** `workOrderId`

| Поле | Тип |
|---|---|
| `workOrderId` | uuid |
| `incidentId` | uuid |
| `primaryIncidentId` | uuid |
| `categoryCode` | string |
| `assetId` | uuid|null |
| `latitude` | numeric |
| `longitude` | numeric |
| `contractorId` | uuid |
| `projectionVersion` | bigint |
| `slaInterval` | {"intervalIndex":"int","slaRuleId":"uuid","reactionDeadline":"timestamp","resolutionDeadline":"timestamp"} |
| `assignedAt` | timestamp |
| `correlationId` | uuid |

**Потребители:**
- Notify Service — уведомить диспетчера УК
- Audit Service — журнал
- Incident Service — обновить статус инцидента в Assigned

**Когда публикуется:** COMMIT транзакции маршрутизации

**Замечания:** SLA запускается одновременно с назначением; активный интервал определяется по SLA_INTERVAL.stopped_at IS NULL

### `WorkOrderAccepted` (v1)

УК приняла наряд

**Топик:** `work-order.events` · **Ключ:** `workOrderId`

| Поле | Тип |
|---|---|
| `workOrderId` | uuid |
| `contractorId` | uuid |
| `acceptedBy` | uuid |
| `acceptedAt` | timestamp |

**Потребители:**
- Audit Service — журнал
- Notify Service — обновление статуса

**Когда публикуется:** COMMIT транзакции принятия

**Замечания:** Первый SLA-интервал не сбрасывается

### `WorkOrderRejectedByContractor` (v1)

УК отклонила наряд, требуется ручной разбор

**Топик:** `work-order.events` · **Ключ:** `workOrderId`

| Поле | Тип |
|---|---|
| `workOrderId` | uuid |
| `contractorId` | uuid |
| `rejectedBy` | uuid |
| `reason` | string |
| `rejectedAt` | timestamp |

**Потребители:**
- Notify Service — уведомить мэрию
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции отклонения

**Замечания:** SLA текущего интервала останавливается с причиной ManualReview; наряд переходит в ManualReview. Если наряд создан по претензии жителя (`sourceComplaintId`), отказ является спором `ResidentDispute`; иначе — `ContractorRejected`. Отказ фиксируется в аудите без автоматического штрафа (ADR-012).

### `WorkOrderAssignedToWorker` (v1)

Наряд назначен одному исполнителю

**Топик:** `work-order.events` · **Ключ:** `workOrderId`

| Поле | Тип |
|---|---|
| `workOrderId` | uuid |
| `contractorId` | uuid |
| `workerId` | uuid |
| `teamId` | uuid|null |
| `assignedAt` | timestamp |

**Потребители:**
- Notify Service — задача в списке исполнителя
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции назначения

**Замечания:** Назначение внутри tenant УК; проверка через WORKER_PROJECTION

### `WorkOrderAssignedToTeamMembers` (v1)

Наряд назначен части бригады с главным

**Топик:** `work-order.events` · **Ключ:** `workOrderId`

| Поле | Тип |
|---|---|
| `workOrderId` | uuid |
| `contractorId` | uuid |
| `teamId` | uuid |
| `workerIds` | uuid[] |
| `leadWorkerId` | uuid |
| `assignedAt` | timestamp |

**Потребители:**
- Notify Service — задачи всем назначенным
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции назначения

**Замечания:** Акт/фото отправляет leadWorkerId

### `WorkOrderAssignedToWholeCrew` (v1)

Наряд назначен всей бригаде

**Топик:** `work-order.events` · **Ключ:** `workOrderId`

| Поле | Тип |
|---|---|
| `workOrderId` | uuid |
| `contractorId` | uuid |
| `teamId` | uuid |
| `foremanId` | uuid |
| `workerIds` | uuid[] |
| `assignedAt` | timestamp |

**Потребители:**
- Notify Service — задачи всем сотрудникам бригады
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции назначения

**Замечания:** Используется штатный бригадир бригады

### `WorkStarted` (v1)

Работы начаты

**Топик:** `work-order.events` · **Ключ:** `workOrderId`

| Поле | Тип |
|---|---|
| `workOrderId` | uuid |
| `startedBy` | uuid |
| `workerIds` | uuid[]|null |
| `startedAt` | timestamp |

**Потребители:**
- Audit Service — журнал
- Notify Service — обновить статус

**Когда публикуется:** COMMIT транзакции начала работ

**Замечания:** workerIds заполнено при групповом старте

### `WorkCompletionSubmitted` (v1)

Отчёт о выполнении отправлен на проверку

**Топик:** `work-order.events` · **Ключ:** `workOrderId`

| Поле | Тип |
|---|---|
| `workOrderId` | uuid |
| `submittedBy` | uuid |
| `leadWorkerId` | uuid|null |
| `attachmentIds` | uuid[] |
| `note` | string|null |
| `submittedAt` | timestamp |

**Потребители:**
- Notify Service — уведомить диспетчера УК
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции отправки отчёта

**Замечания:** SLA продолжает идти до решения диспетчера

### `WorkCompletionRejected` (v1)

Диспетчер отклонил отчёт исполнителей

**Топик:** `work-order.events` · **Ключ:** `workOrderId`

| Поле | Тип |
|---|---|
| `workOrderId` | uuid |
| `reviewedBy` | uuid |
| `comments` | string |
| `reviewedAt` | timestamp |

**Потребители:**
- Notify Service — уведомить исполнителей
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции отклонения отчёта

**Замечания:** Задача возвращается исполнителям, SLA не сбрасывается

### `WorkOrderWorkersReassigned` (v1)

Диспетчер изменил состав исполнителей

**Топик:** `work-order.events` · **Ключ:** `workOrderId`

| Поле | Тип |
|---|---|
| `workOrderId` | uuid |
| `workerIds` | uuid[] |
| `leadWorkerId` | uuid|null |
| `teamId` | uuid|null |
| `reassignedAt` | timestamp |

**Потребители:**
- Notify Service — обновить списки задач
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции переназначения

**Замечания:** Возможно до начала работ или после отклонения отчёта

### `WorkOrderClosed` (v1)

Наряд закрыт после принятия отчёта или по другому итогу (отмена, переназначение)

**Топик:** `work-order.events` · **Ключ:** `workOrderId`

| Поле | Тип |
|---|---|
| `workOrderId` | uuid |
| `incidentId` | uuid |
| `incidentIds` | uuid[] — все связанные инциденты: primary и duplicate |
| `closedAt` | timestamp |
| `closedBy` | uuid|null |
| `closeReason` | string: Resolved | Cancelled | Reassigned |
| `attachmentIds` | uuid[] — доказательства принятой работы |
| `completionId` | uuid|null |

**Потребители:**
- Incident Service — при `Resolved` открыть окно 7 дней каждому жителю по `incidentIds`; при `Cancelled`/`Reassigned` окно не открывать
- Audit Service — журнал

**Когда публикуется:** COMMIT принятия отчёта в W-10 или COMMIT другого закрытия наряда

**Замечания:** Одно событие на WorkOrder, даже при нескольких инцидентах. Для `Resolved` W-10 уже закрывает наряд и запускает решение жителей; `IncidentClosed` закрывает каждый инцидент отдельно. `WorkOrderResolved` не публикуется. После претензии жителя новый WorkOrder по ADR-007 создаётся только после её принятия диспетчером либо по решению мэрии; старый не переоткрывается.

### `SlaViolationDetected` (v1)

Зафиксировано нарушение SLA

**Топик:** `work-order.events` · **Ключ:** `workOrderId`

| Поле | Тип |
|---|---|
| `violationId` | uuid |
| `workOrderId` | uuid |
| `slaIntervalId` | uuid |
| `contractorId` | uuid |
| `breachType` | string: Reaction | Resolution |
| `deadlineAt` | timestamp |
| `detectedAt` | timestamp |
| `overdueMinutes` | int (snapshot) |

**Потребители:**
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции SLA-сканера

**Замечания:** На один интервал создаётся не более одного нарушения; если пропущены оба срока, фиксируется `Reaction`. Поля события — снапшот на момент обнаружения.

### `ManualReviewOpened` (v1)

Наряд передан на ручной разбор мэрии

**Топик:** `work-order.events` · **Ключ:** `workOrderId`

| Поле | Тип |
|---|---|
| `manualReviewId` | uuid |
| `workOrderId` | uuid |
| `incidentId` | uuid |
| `kind` | string: ContractorRejected | ResidentDispute | Other |
| `reason` | string |
| `createdAt` | timestamp |

**Потребители:**
- Notify Service — уведомить мэрию
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции открытия разбора

**Замечания:** `ResidentDispute` создаётся при отказе от наряда, созданного по претензии; `ContractorRejected` — при отказе от обычного наряда; `Other` — когда маршрутизация или SLA не позволили создать обычный наряд.

### `ManualReviewDecisionRecorded` (v1)

Мэрия приняла решение по ручному разбору

**Топик:** `work-order.events` · **Ключ:** `workOrderId`

| Поле | Тип |
|---|---|
| `manualReviewId` | uuid |
| `workOrderId` | uuid |
| `incidentIds` | uuid[] — инциденты, затронутые решением |
| `kind` | string: ContractorRejected | ResidentDispute | Other |
| `decision` | string: Rework | ConfirmCompletion | ReassignContractor | CancelIncident |
| `decisionReason` | string |
| `newContractorId` | uuid|null |
| `resultWorkOrderId` | uuid|null — наряд, в котором продолжается работа |
| `decidedBy` | uuid |
| `decidedAt` | timestamp |

**Потребители:**
- Incident Service — ConfirmCompletion и CancelIncident закрывают инциденты из `incidentIds`
- Audit Service — журнал
- Notify Service — уведомить стороны

**Когда публикуется:** COMMIT транзакции решения

**Замечания:** Решения по ADR-012. SLA на время разбора остановлен (ADR-013). `Rework` возвращает тот же наряд в `Assigned` с новым интервалом; `ReassignContractor` создаёт новый наряд; `ConfirmCompletion` и `CancelIncident` закрывают затронутые инциденты с `AdminDecision`.

## Billing Service

### `PenaltyIssued` (v1)

Штраф выставлен по нарушению SLA

**Топик:** `billing.events` · **Ключ:** `penaltyId`

| Поле | Тип |
|---|---|
| `penaltyId` | uuid |
| `workOrderId` | uuid |
| `contractorId` | uuid |
| `amount` | numeric |
| `currency` | string |
| `calculationMode` | string: Automatic | Manual |
| `appliedTermId` | uuid |
| `issuedAt` | timestamp |
| `dueAt` | timestamp |

**Потребители:**
- Audit Service — журнал
- Notify Service — уведомить УК

**Когда публикуется:** COMMIT транзакции начисления

**Замечания:** Может быть IgnoredByContract, тогда событие не публикуется, а SLA_VIOLATION_RECEIVED получает статус

### `PenaltyDisputed` (v1)

Подрядчик оспорил штраф

**Топик:** `billing.events` · **Ключ:** `penaltyId`

| Поле | Тип |
|---|---|
| `penaltyId` | uuid |
| `raisedBy` | uuid |
| `reason` | string |
| `raisedAt` | timestamp |

**Потребители:**
- Audit Service — журнал
- Notify Service — уведомить мэрию

**Когда публикуется:** COMMIT транзакции оспаривания

**Замечания:** Статус штрафа переходит в Disputed Отложено после MVP.

### `PenaltyResolved` (v1)

Решение по спору о штрафе

**Топик:** `billing.events` · **Ключ:** `penaltyId`

| Поле | Тип |
|---|---|
| `penaltyId` | uuid |
| `outcome` | string: Accepted | Rejected | Waived |
| `reviewedBy` | uuid |
| `decisionComment` | string |
| `decidedAt` | timestamp |

**Потребители:**
- Audit Service — журнал
- Notify Service — уведомить УК

**Когда публикуется:** COMMIT транзакции решения

**Замечания:** Waived — штраф отменён; Accepted — штраф подтверждён Отложено после MVP.

### `InvoiceIssued` (v1)

Счёт по штрафам за период сформирован

**Топик:** `billing.events` · **Ключ:** `invoiceId`

| Поле | Тип |
|---|---|
| `invoiceId` | uuid |
| `contractorId` | uuid |
| `period` | string: YYYY-MM |
| `totalAmount` | numeric |
| `penaltyIds` | uuid[] |
| `issuedAt` | timestamp |
| `dueDate` | date |

**Потребители:**
- Audit Service — журнал
- Notify Service — уведомить УК

**Когда публикуется:** COMMIT транзакции выставления счёта

**Замечания:** Штрафы переходят в статус Invoiced Отложено после MVP.

### `InvoicePaymentRegistered` (v1)

Оплата по счёту зарегистрирована

**Топик:** `billing.events` · **Ключ:** `invoiceId`

| Поле | Тип |
|---|---|
| `invoiceId` | uuid |
| `paymentId` | uuid |
| `amount` | numeric |
| `paidAt` | date |
| `paymentRef` | string |

**Потребители:**
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции регистрации платежа

**Замечания:** Обновляет paidAmount счёта Отложено после MVP.

## File Storage Service

### `AttachmentUploaded` (v1)

Файл загружен по временной ссылке

**Топик:** `attachment.events` · **Ключ:** `attachmentId`

| Поле | Тип |
|---|---|
| `attachmentId` | uuid |
| `ownerId` | uuid |
| `tenantId` | uuid|null |
| `contentType` | string |
| `sizeBytes` | bigint |
| `uploadedAt` | timestamp |

**Потребители:**
- Notify Service — не требуется
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции подтверждения загрузки

**Замечания:** Клиент подтверждает загрузку сам; сервис проверяет наличие объекта в MinIO. `objectKey` в событие не передаётся: внутренняя раскладка хранилища не является частью контракта

### `AttachmentScanCompleted` (v1)

Антивирусная проверка файла завершена

**Топик:** `attachment.events` · **Ключ:** `attachmentId`

| Поле | Тип |
|---|---|
| `attachmentId` | uuid |
| `result` | string: Clean | Infected | Error |
| `scannedAt` | timestamp |

**Потребители:**
- File Storage Service — обновить статус вложения

**Когда публикуется:** COMMIT транзакции результата сканирования

**Замечания:** При Infected вложение переходит в Rejected Отложено после MVP.

### `AttachmentOrphanDetected` (v1)

Файл не привязан за TTL, кандидат на удаление

**Топик:** `attachment.events` · **Ключ:** `attachmentId`

| Поле | Тип |
|---|---|
| `attachmentId` | uuid |
| `detectedAt` | timestamp |
| `scheduledDeleteAt` | timestamp |

**Потребители:**
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции обнаружения осиротевшего файла

**Замечания:** Удаление выполняется позже отдельным процессом Отложено после MVP.

## Notify Service

### `NotificationDelivered` (v1)

Уведомление доставлено получателю

**Топик:** `notification.events` · **Ключ:** `notificationId`

| Поле | Тип |
|---|---|
| `notificationId` | uuid |
| `recipientId` | uuid |
| `channel` | string: InApp | Email |
| `deliveredAt` | timestamp |

**Потребители:**
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции доставки

**Замечания:** Для отслеживания доставки

### `NotificationFailed` (v1)

Уведомление не доставлено

**Топик:** `notification.events` · **Ключ:** `notificationId`

| Поле | Тип |
|---|---|
| `notificationId` | uuid |
| `recipientId` | uuid |
| `channel` | string: InApp | Email |
| `attempt` | int |
| `failureReason` | string |
| `failedAt` | timestamp |

**Потребители:**
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции неудачной доставки

**Замечания:** Повторные попытки делаются самим Notify

## NSI Service

### `CatalogVersionPublished` (v1)

Новая версия справочника опубликована

**Топик:** `nsi.catalog.events` · **Ключ:** `scope`

| Поле | Тип |
|---|---|
| `scope` | string: Cities | CoverageAreas | Organizations | Categories | Facilities | Employees | Teams | SLARules |
| `catalogVersion` | bigint |
| `checksum` | string |
| `publishedBy` | uuid |
| `publishedAt` | timestamp |

**Потребители:**
- Dispatch Service — обновить GIS_PROJECTION, SLA_RULE, TEAM_PROJECTION, WORKER_PROJECTION, FACILITY_PROJECTION
- Notify Service — не требуется

**Когда публикуется:** COMMIT транзакции публикации версии

**Замечания:** Dispatch запрашивает снимок новой версии по API NSI; событие только сигналит об изменении

### `FacilityResponsibilityChanged` (v1)

Изменена ответственность по объекту

**Топик:** `nsi.catalog.events` · **Ключ:** `scope`

| Поле | Тип |
|---|---|
| `facilityId` | uuid |
| `categoryCode` | string |
| `organizationId` | uuid|null |
| `validFrom` | timestamp |
| `validTo` | timestamp|null |
| `changedAt` | timestamp |

**Потребители:**
- Dispatch Service — обновить FACILITY_RESPONSIBILITY_PROJECTION
- Audit Service — журнал

**Когда публикуется:** COMMIT транзакции изменения ответственности

**Замечания:** Влияет на маршрутизацию по объекту
