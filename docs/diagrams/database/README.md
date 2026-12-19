# Схемы баз данных

Каждый сервис владеет собственным хранилищем. Сервисы не читают таблицы друг друга.

## Исходники и экспорт

- **`.mmd`** — исходник схемы (Mermaid ER). Правится вручную.
- **PNG** для PostgreSQL-схем — производный артефакт, лежит в [../../generated/database/](../../generated/database/). Пересобирается из `.mmd`, вручную не правится. Audit использует ClickHouse, поэтому его исполняемая схема дана отдельно в DDL.

## Схемы

| Сервис | Исходник | PNG / DDL | Содержимое |
|---|---|---|---|
| Incident Service | [incident-service.mmd](incident-service.mmd) | [PNG](../../generated/database/incident_db.png) | Обращения, инциденты, решения жителя, окна подтверждения |
| Dispatch Service | [dispatch-service.mmd](dispatch-service.mmd) | [PNG](../../generated/database/dispatch_db.png) | Наряды, SLA, назначения, проекции справочников |
| Billing Service | [billing-service.mmd](billing-service.mmd) | [PNG](../../generated/database/billing_db.png) | Договоры, штрафы, счета |
| NSI Service | [nsi-service.mmd](nsi-service.mmd) | [PNG](../../generated/database/nsi_db.png) | Справочники, объекты, зоны, сотрудники |
| File Storage Service | [file-storage-service.mmd](file-storage-service.mmd) | [PNG](../../generated/database/file_storage_db.png) | Вложения и сессии загрузки |
| Audit Service | [audit-service.mmd](audit-service.mmd) | [ClickHouse DDL](../../../deploy/clickhouse/init/001-audit.sql) | Неизменяемый журнал событий и карантин некорректных сообщений |
| Notify Service | [notify-service.mmd](notify-service.mmd) | [PNG](../../generated/database/notify_db.png) | Уведомления и доставка |

Все схемы вместе можно открыть в просмотрщике: [../../generated/diagrams.html](../../generated/diagrams.html).

## Общие принципы схем

1. **Outbox** используется публикующими сервисами; его структура единая во всех PostgreSQL-схемах: `eventId` для идемпотентности, `aggregateType` и `aggregateId` для привязки к сущности и ключа партиции, `attempts` и `nextAttemptAt` для повторов. См. [ADR-019](../../architecture/decisions/019-unified-outbox-aggregate-contract.md). Audit — исключение: он только читает Kafka и использует offsets consumer group без Inbox.
2. **Денормализация допустима** осознанно: снимки данных для аудита и отчётности.
3. **Версии проекций** фиксируются в строках проекционных таблиц.
4. **Поля истории статусов** в сервисах не ведутся — история восстанавливается из Audit.

## Отдельные замечания

- **Dispatch:** отдельного `activeSlaIntervalId` нет: активный интервал определяется по `SLA_INTERVAL.stopped_at IS NULL` и частичному уникальному индексу. `RESIDENT_COMPLAINT` хранит исходные данные претензии, а `WORK_ORDER.sourceComplaintId` отмечает созданный по ней наряд. `MANUAL_REVIEW` хранит причину, вид и решение мэрии; открытый разбор на наряд не более одного.
- **NSI:** `FACILITY` — плоский справочник без иерархии, мягкая ссылка `parentRefId` только для отображения.
- **Incident:** о нарядах не знает; `INCIDENT_COMPLAINT_WINDOW.sourceWorkOrderId` — лишь идентификатор для аудита.
- **Audit:** собственный `OUTBOX` не нужен — сервис только читает Kafka. ClickHouse DDL — в `deploy/clickhouse/init/001-audit.sql`; поиск по агрегату использует сортировочный ключ `(aggregate_type, aggregate_id, occurred_at, event_id)`. Kafka group offsets не копируются в базу. Повторы с одинаковым `event_id` физически сохраняются; запросы сворачивают их логически и должны выявлять расхождения `raw_sha256`.

## Как пересобрать PNG

```bash
npx @mermaid-js/mermaid-cli -i docs/diagrams/database/incident-service.mmd \
  -o docs/generated/database/incident_db.png -w 3000 -b '#111318'
```
