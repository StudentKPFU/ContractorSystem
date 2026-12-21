# Архитектурные решения (ADR)

Решения фиксируются коротко, чтобы позже было понятно, почему сделано именно так.

## Формат

```text
# ADR-NNN. Название
Статус: Принято | Предложено | Заменено (ADR-XXX)
Дата: YYYY-MM-DD

## Контекст
Почему возник вопрос

## Решение
Что решено

## Последствия
Что это даёт и чем мы за это платим
```

## Реестр

| ADR | Название | Статус |
|---|---|---|
| [001](001-kafka-instead-of-rabbitmq.md) | Kafka вместо RabbitMQ | Принято |
| [002](002-outbox-inbox.md) | Transactional Outbox и Inbox | Принято |
| [003](003-local-projection-nsi.md) | Локальные версионированные проекции NSI | Принято |
| [004](004-object-responsibility-priority.md) | Приоритет объекта над зоной | Принято |
| [005](005-flat-facility-model.md) | Плоский справочник объектов | Принято |
| [006](006-uncoupled-incident-and-workorder.md) | Incident не знает о Work Order | Принято |
| [007](007-new-workorder-on-complaint.md) | Новый наряд на повторную претензию | Принято |
| [008](008-complaint-window.md) | Окно подтверждения жителем | Принято |
| [009](009-mvp-no-external-crews.md) | Отсутствие внешних бригад в MVP | Принято |
| [010](010-employees-in-nsi.md) | Сотрудники и бригады в NSI | Принято |
| [011](011-sla-violation-snapshot.md) | Нарушение SLA как снапшот | Принято |
| [012](012-manual-review-decisions.md) | Решения ручного разбора мэрией | Принято |
| [013](013-sla-stopped-during-review.md) | SLA останавливается на время разбора | Принято |
| [014](014-no-business-calendar.md) | Календарь рабочих часов не используется | Принято |
| [015](015-duplicate-detection-rules.md) | Правила определения дубликатов | Принято |
| [016](016-identity-ldap-keycloak-nsi.md) | Связь идентификаторов LDAP, Keycloak и NSI | Принято |
| [017](017-notifications-signalr-email.md) | Уведомления: SignalR и email | Принято |
| [018](018-single-kafka-broker-mvp.md) | Один брокер Kafka в MVP | Принято |
| [019](019-unified-outbox-aggregate-contract.md) | Единый контракт Outbox: aggregateType и aggregateId | Принято |
| [020](020-work-order-closure-and-resident-decision.md) | Закрытие наряда и решение жителей | Принято |
| [021](021-role-based-work-order-lists.md) | Ролевые списки нарядов и карточка | Принято |
| [022](022-command-responses-without-full-card.md) | Ответы команд не возвращают полную карточку наряда | Принято |
| [023](023-audit-clickhouse-event-store.md) | ClickHouse как журнал Audit Service | Принято |
| [024](024-frontend-blazor-wasm.md) | Клиентское приложение: Blazor WASM и раздача через шлюз | Принято |
| [025](025-dispatcher-work-order-queue-extensions.md) | Расширение API очереди и карточки наряда для панели диспетчера | Принято |
| [026](026-notify-signalr-signals-mvp.md) | SignalR-сигналы Notify без хранения и email в MVP | Принято |
| [027](027-event-contract-source-generator.md) | Метаданные контрактов событий из Roslyn-генератора | Принято |
| [028](028-postgis-geometry-and-routing.md) | Геометрия объектов и маршрутизация по PostGIS | Принято |
| [029](029-ai-category-suggestion.md) | Необязательная AI-подсказка категории обращения | Принято |
