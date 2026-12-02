# Контракты

Копии JSON-схем событий, по которым проверяются контрактные тесты.

| Файл | Источник |
|---|---|
| `envelope.schema.json` | [docs/events/contracts/envelope.schema.json](../docs/events/contracts/envelope.schema.json) |
| `incident-created.schema.json` | [docs/events/contracts/incident-created.schema.json](../docs/events/contracts/incident-created.schema.json) |

**Источник истины — `docs/events/contracts/`.** Файлы в этом каталоге вручную не правятся:
они обновляются копированием из `docs/`, чтобы тесты проверяли ровно тот контракт,
который опубликован в документации.

Схемы читает `tests/Contract.Tests` — они копируются в каталог сборки тестового проекта.
