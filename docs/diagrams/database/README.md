# Схемы баз данных

Каждый сервис владеет собственной базой. Сервисы не читают таблицы друг друга.

## Исходники и экспорт

- **`.mmd`** — исходник схемы (Mermaid ER). Правится вручную.
- **PNG** — производный артефакт, лежит в [../../generated/database/](../../generated/database/). Пересобирается из `.mmd`, вручную не правится.

## Схемы

| Сервис | Исходник | PNG | Содержимое |
|---|---|---|---|
| Incident Service | [incident-service.mmd](incident-service.mmd) | [PNG](../../generated/database/incident_db.png) | Обращения, инциденты, решения жителя, окна подтверждения |
| Dispatch Service | [dispatch-service.mmd](dispatch-service.mmd) | [PNG](../../generated/database/dispatch_db.png) | Наряды, SLA, назначения, проекции справочников |
| Billing Service | [billing-service.mmd](billing-service.mmd) | [PNG](../../generated/database/billing_db.png) | Договоры, штрафы, счета |
| NSI Service | [nsi-service.mmd](nsi-service.mmd) | [PNG](../../generated/database/nsi_db.png) | Справочники, объекты, зоны, сотрудники |
| File Storage Service | [file-storage-service.mmd](file-storage-service.mmd) | [PNG](../../generated/database/file_storage_db.png) | Вложения и сессии загрузки |
| Audit Service | [audit-service.mmd](audit-service.mmd) | [PNG](../../generated/database/audit_db.png) | Журнал событий и проекции |
| Notify Service | [notify-service.mmd](notify-service.mmd) | [PNG](../../generated/database/notify_db.png) | Уведомления и доставка |

Все схемы вместе можно открыть в просмотрщике: [../../generated/diagrams.html](../../generated/diagrams.html).

## Общие принципы схем

1. **Outbox и Inbox** есть в каждом сервисе, который публикует или читает события. Структура `OUTBOX` единая во всех схемах: `eventId` для идемпотентности, `aggregateType` и `aggregateId` для привязки к сущности и ключа партиции, `attempts` и `nextAttemptAt` для повторов. См. [ADR-019](../../architecture/decisions/019-unified-outbox-aggregate-contract.md).
2. **Денормализация допустима** осознанно: снимки данных для аудита и отчётности.
3. **Версии проекций** фиксируются в строках проекционных таблиц.
4. **Поля истории статусов** в сервисах не ведутся — история восстанавливается из Audit.

## Отдельные замечания

- **Dispatch:** отдельного `activeSlaIntervalId` нет: активный интервал определяется по `SLA_INTERVAL.stopped_at IS NULL` и частичному уникальному индексу. `openManualReviewId` появится вместе с таблицей `MANUAL_REVIEW` (C-07).
- **NSI:** `FACILITY` — плоский справочник без иерархии, мягкая ссылка `parentRefId` только для отображения.
- **Incident:** о нарядах не знает; `INCIDENT_COMPLAINT_WINDOW.sourceWorkOrderId` — лишь идентификатор для аудита.
- **Audit:** собственный `OUTBOX` не нужен — сервис только читает события. Агрегат события хранится в `EVENT_STORE.aggregateType` и `EVENT_STORE.aggregateId`.

## Как пересобрать PNG

```bash
npx @mermaid-js/mermaid-cli -i docs/diagrams/database/incident-service.mmd \
  -o docs/generated/database/incident_db.png -w 3000 -b '#111318'
```
