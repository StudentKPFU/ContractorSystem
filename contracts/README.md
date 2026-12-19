# Контракты

Копии JSON-схем событий, по которым проверяются контрактные тесты и CI.

| Файл | Источник |
|---|---|
| `event-envelope.schema.json` | [docs/events/contracts/event-envelope.schema.json](../docs/events/contracts/event-envelope.schema.json) |
| `incident/incident-created.schema.json` | [docs/events/contracts/incident/incident-created.schema.json](../docs/events/contracts/incident/incident-created.schema.json) |
| `incident/resident-decision-received.schema.json` | [docs/events/contracts/incident/resident-decision-received.schema.json](../docs/events/contracts/incident/resident-decision-received.schema.json) |
| `incident/incident-closed.schema.json` | [docs/events/contracts/incident/incident-closed.schema.json](../docs/events/contracts/incident/incident-closed.schema.json) |
| `dispatch/work-order-assigned.schema.json` | [docs/events/contracts/dispatch/work-order-assigned.schema.json](../docs/events/contracts/dispatch/work-order-assigned.schema.json) |
| `dispatch/work-order-accepted.schema.json` | [docs/events/contracts/dispatch/work-order-accepted.schema.json](../docs/events/contracts/dispatch/work-order-accepted.schema.json) |
| `dispatch/work-order-rejected-by-contractor.schema.json` | [docs/events/contracts/dispatch/work-order-rejected-by-contractor.schema.json](../docs/events/contracts/dispatch/work-order-rejected-by-contractor.schema.json) |
| `dispatch/work-order-assigned-to-worker.schema.json` | [docs/events/contracts/dispatch/work-order-assigned-to-worker.schema.json](../docs/events/contracts/dispatch/work-order-assigned-to-worker.schema.json) |
| `dispatch/work-order-assigned-to-team-members.schema.json` | [docs/events/contracts/dispatch/work-order-assigned-to-team-members.schema.json](../docs/events/contracts/dispatch/work-order-assigned-to-team-members.schema.json) |
| `dispatch/work-order-assigned-to-whole-crew.schema.json` | [docs/events/contracts/dispatch/work-order-assigned-to-whole-crew.schema.json](../docs/events/contracts/dispatch/work-order-assigned-to-whole-crew.schema.json) |
| `dispatch/work-order-workers-reassigned.schema.json` | [docs/events/contracts/dispatch/work-order-workers-reassigned.schema.json](../docs/events/contracts/dispatch/work-order-workers-reassigned.schema.json) |
| `dispatch/work-started.schema.json` | [docs/events/contracts/dispatch/work-started.schema.json](../docs/events/contracts/dispatch/work-started.schema.json) |
| `dispatch/work-completion-submitted.schema.json` | [docs/events/contracts/dispatch/work-completion-submitted.schema.json](../docs/events/contracts/dispatch/work-completion-submitted.schema.json) |
| `dispatch/work-completion-rejected.schema.json` | [docs/events/contracts/dispatch/work-completion-rejected.schema.json](../docs/events/contracts/dispatch/work-completion-rejected.schema.json) |
| `dispatch/work-order-closed.schema.json` | [docs/events/contracts/dispatch/work-order-closed.schema.json](../docs/events/contracts/dispatch/work-order-closed.schema.json) |
| `dispatch/sla-violation-detected.schema.json` | [docs/events/contracts/dispatch/sla-violation-detected.schema.json](../docs/events/contracts/dispatch/sla-violation-detected.schema.json) |

Раскладка каталогов повторяет `$id` схем: конверт с `$id` `…/contracts/event-envelope.schema.json`
лежит в корне, событие с `$id` `…/contracts/incident/incident-created.schema.json` — в `incident/`.
Ссылки между схемами относительные (`"$ref": "../event-envelope.schema.json"`) и разрешаются
по `$id`, поэтому копии работают без правки путей.

**Источник истины — `docs/events/contracts/`.** Файлы в этом каталоге вручную не правятся:
они обновляются копированием из `docs/`, чтобы тесты проверяли ровно тот контракт,
который опубликован в документации. Схемы остальных событий добавляются по мере их реализации.

Схемы читает `tests/Contract.Tests` — каталог целиком копируется в каталог сборки тестового проекта.
Совпадение копий с источниками проверяет CI — `node deploy/ci/check-schemas.mjs`.

Новое событие: схема в `docs/events/contracts/<путь>/`, копия в `contracts/<путь>/`,
затем `node deploy/ci/generate-contracts.mjs` — событие попадёт в манифест
`deploy/ci/contracts.yml` со статусом `implemented` по наличию C#-класса контракта.
