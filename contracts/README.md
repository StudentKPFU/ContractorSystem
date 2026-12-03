# Контракты

Копии JSON-схем событий, по которым проверяются контрактные тесты.

| Файл | Источник |
|---|---|
| `event-envelope.schema.json` | [docs/events/contracts/event-envelope.schema.json](../docs/events/contracts/event-envelope.schema.json) |
| `incident/incident-created.schema.json` | [docs/events/contracts/incident/incident-created.schema.json](../docs/events/contracts/incident/incident-created.schema.json) |

Раскладка каталогов повторяет `$id` схем: конверт с `$id` `…/contracts/event-envelope.schema.json`
лежит в корне, событие с `$id` `…/contracts/incident/incident-created.schema.json` — в `incident/`.
Ссылки между схемами относительные (`"$ref": "../event-envelope.schema.json"`) и разрешаются
по `$id`, поэтому копии работают без правки путей.

**Источник истины — `docs/events/contracts/`.** Файлы в этом каталоге вручную не правятся:
они обновляются копированием из `docs/`, чтобы тесты проверяли ровно тот контракт,
который опубликован в документации. Схемы остальных событий добавляются по мере их реализации.

Схемы читает `tests/Contract.Tests` — каталог целиком копируется в каталог сборки тестового проекта.
