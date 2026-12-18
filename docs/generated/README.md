# Сгенерированные артефакты

Здесь лежат производные файлы: HTML-просмотрщики, PNG/SVG-экспорты схем.

**Правило:** не редактировать вручную. Пересобирать из исходников в `docs/`.

## Содержимое

| Файл | Источник |
|---|---|
| [database/](database/) | PNG-экспорты схем БД из `docs/diagrams/database/*.mmd` |
| [diagrams.html](diagrams.html) | `docs/diagrams/database/*.mmd` — интерактивный просмотрщик, создаётся `node deploy/ci/generate-database-viewer.mjs` |
| [event-catalog.html](event-catalog.html) | `docs/events/catalog.json` + `docs/events/event-flow.mmd` |
| [event-flow-dark.png](event-flow-dark.png) | `docs/events/event-flow.mmd` |

### PNG схем БД

| Схема | Файл |
|---|---|
| Incident Service | [incident_db.png](database/incident_db.png) |
| Dispatch Service | [dispatch_db.png](database/dispatch_db.png) |
| Billing Service | [billing_db.png](database/billing_db.png) |
| NSI Service | [nsi_db.png](database/nsi_db.png) |
| File Storage Service | [file_storage_db.png](database/file_storage_db.png) |
| Notify Service | [notify_db.png](database/notify_db.png) |

Для Audit диаграмма показывается в HTML-просмотрщике; исполняемая схема ClickHouse находится в [DDL](../../deploy/clickhouse/init/001-audit.sql). Ранее созданный PostgreSQL PNG удалён как устаревший.

## Как пересобрать

```bash
# HTML-просмотрщик баз данных
node deploy/ci/generate-database-viewer.mjs

# PNG схемы БД
npx @mermaid-js/mermaid-cli -i docs/diagrams/database/incident-service.mmd \
  -o docs/generated/database/incident_db.png -w 3000 -b '#111318'

# PNG схемы потока событий
npx @mermaid-js/mermaid-cli -i docs/events/event-flow.mmd \
  -o docs/generated/event-flow-dark.png -w 4000 -b '#111318'

# HTML-просмотрщики открываются локально в браузере
open docs/generated/diagrams.html
open docs/generated/event-catalog.html
```
