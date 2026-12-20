# AGENTS.md — памятка для агентов

Выжимка для быстрого входа в проект. Полные правила — в [CONTRIBUTING.md](CONTRIBUTING.md)
и [docs/](docs/README.md); эта памятка не заменяет их, а указывает, что читать и чего не ломать.

## О проекте

ContractorSystem — платформа диспетчеризации инцидентов «Умного города» и контроля SLA
подрядных организаций: микросервисы .NET 10, события через Kafka, PostgreSQL/PostGIS, MinIO,
Keycloak/OpenLDAP. Репозиторий **docs-first**: код и документация меняются в одном PR.

Обязательные источники истины:
- термины — [docs/domain/glossary.md](docs/domain/glossary.md) (Report ≠ Incident ≠ Work Order; диспетчер закрывает наряд, житель подтверждает инцидент);
- архитектура и решения — [docs/architecture/overview.md](docs/architecture/overview.md), [реестр ADR](docs/architecture/decisions/README.md) (ADR-004: ответственность по объекту приоритетнее зоны; ADR-006: Incident не знает о Work Order);
- события — [docs/events/catalog.md](docs/events/catalog.md), правила — [docs/events/README.md](docs/events/README.md);
- локальная инфраструктура — [deploy/README.md](deploy/README.md), контракты — [contracts/README.md](contracts/README.md);
- клиентское приложение — [src/Web/ContractorSystem.Web/README.md](src/Web/ContractorSystem.Web/README.md), решение [ADR-024](docs/architecture/decisions/024-frontend-blazor-wasm.md); пагинация списков API — [docs/architecture/api-pagination.md](docs/architecture/api-pagination.md).

## Карта исходников

- `ContractorSystem.slnx` — решение (slnx, не .sln).
- `src/Contracts/` — `Common`, `Events` (конверт, топики, тела событий `*V1`), `Messaging` (Outbox/Inbox/Kafka), `Nsi` (gRPC proto).
- `src/Generators/` — `Contracts.Generators`: Roslyn-генератор имён, свойств и реестра метаданных событий.
- `src/Services/<Name>Service/{Domain,Application,Infrastructure,Api}` — сервисы. Реальный код: Incident, Dispatch, NSI, FileStorage, Audit (журнал в ClickHouse), Notify (SignalR-сигналы). Заготовки: Billing.
- `src/Web/ContractorSystem.Web/` — клиентское приложение Blazor WASM + MudBlazor (UI для всех ролей, ADR-024).
- `src/ApiGateway/` — YARP-шлюз с Keycloak OIDC (порт 5233): раздача клиента, MVC-контроллеры в `Controllers/`. `src/Client/` — dev-only консоль ручного теста API, не production UI.
- `tests/` — `Domain.Tests`, `Contract.Tests`, `Generators.Tests`, `Integration.Tests` (Testcontainers), `Architecture.Tests` (пустая заготовка).
- `contracts/` — копии JSON-схем из `docs/events/contracts/` для тестов; **руками не правится**.
- `docs/generated/` — генерируемые артефакты; руками не правится.

## Команды

```bash
dotnet build ContractorSystem.slnx --configuration Release     # warnings = errors
dotnet test ContractorSystem.slnx --configuration Release      # Integration.Tests требуют Docker
dotnet format ContractorSystem.slnx --verify-no-changes --severity info
node deploy/ci/check-schemas.mjs                               # схемы, копии contracts/, манифест
node deploy/ci/generate-contracts.mjs                          # обновить deploy/ci/contracts.yml
cp deploy/.env.example deploy/.env && docker compose -f deploy/docker-compose.yml up -d
dotnet run --project src/Services/<Name>Service/<Name>Service.Api
dotnet run --project src/ApiGateway/ApiGateway                 # шлюз + клиент: http://localhost:5233/
dotnet tool restore && dotnet ef migrations add <Name> --project src/Services/<Name>Service/<Name>Service.Infrastructure
```

Профили compose: `auth` (Keycloak+LDAP), `mail` (Mailpit), `cache`, `tools` (kafka-ui :8090).
Подробнее — [deploy/README.md](deploy/README.md), [src/Client/Client/README.md](src/Client/Client/README.md) и [src/Web/ContractorSystem.Web/README.md](src/Web/ContractorSystem.Web/README.md).

## Конвенции кода

- `net10.0`, SDK из `global.json`, `Nullable`, `ImplicitUsings`, `TreatWarningsAsErrors`. Версии пакетов — только в `Directory.Packages.props` (csproj без Version).
- Слои: `Domain` — чистые сущности (private set, приватный ctor для EF, статические фабрики/переходы); `Application` — MediatR-команды/абстракции/интерфейс DbContext; `Infrastructure` — EF-конфигурации, миграции, адаптеры; `Api` — контроллеры, `Program` **не static** (нужен для `WebApplicationFactory<Program>`).
- Стиль: `sealed` по умолчанию, file-scoped namespaces, primary constructors, collection expressions, `required`/`init`. XML-doc на русском у всех публичных типов и членов; комментарии объясняют «почему» со ссылками на ADR/STUB.
- Время — только `DateTimeOffset`; в доменные методы передаётся явный `now`. Новые id — `Guid.CreateVersion7()`.
- Ошибки: домен бросает `InvalidOperationException`, прикладной слой — отдельные `sealed`-исключения (`XxxNotFoundException`, `XxxAccessDeniedException`, `XxxStateConflictException`, `XxxValidationException`); контроллер переводит их в `ProblemDetails` (`problem+json`) с `correlationId`. Доменные исключения наружу не выпускать.
- Шлюз: собственные эндпоинты — только MVC-контроллеры (`AuthController`: `/login`, `/logout`, `/api/auth/me`; `ApiFallbackController`: `problem+json` для неизвестных `/api/*`); minimal API для своих эндпоинтов не используется; маршруты YARP — в `appsettings.json`.

## Клиентское приложение

- `src/Web/ContractorSystem.Web` — Blazor WASM + MudBlazor: статику раздаёт API Gateway, вход через Keycloak, токенов в браузере нет (сессия — HttpOnly-cookie, состояние из `/api/auth/me`).
- Одна главная `/` (`RoleHome`): содержимое и меню перестраиваются под роль; детальные экраны — отдельные маршруты с `[Authorize(Roles = ...)]`. Защита данных — на API, клиентский guard только для навигации.
- Списки API — страничная пагинация: `page`, `pageSize` (1..100, по умолчанию 20), `sort`, `order` → `{items, page, pageSize, totalCount, totalPages}` (см. `docs/architecture/api-pagination.md`).
- Автотестов UI нет: проверка ручная по чек-листу [src/Web/ContractorSystem.Web/README.md](src/Web/ContractorSystem.Web/README.md).

## События и Kafka

- Ключ партиционирования — `aggregateId`. Бизнес-изменение и запись в Outbox — в одной транзакции; Inbox дедуплицирует по `(consumerName, eventId)`; исчерпание попыток — DLQ `{topic}.dlq` / `outbox.dlq`.
- Тело события: `sealed partial record <Event>V<n> : IEventContract` с `[EventContract("...", n, Topics.X, "AggregateType")]`; `EventType`, `EventVersion`, `EventTypeNames` и реестр генерируются. `[JsonPropertyName]` camelCase, топики только из `Topics`, сериализация только через `EventSerializer` (ADR-027).
- **Любое новое поле — новая версия контракта**: сериализатор запрещает неизвестные поля.
- Изменение события: схема в `docs/events/contracts/` → копия в `contracts/` → `catalog.md` и `catalog.json` → `node deploy/ci/generate-contracts.mjs` → контрактный тест.

## Тесты

- xunit; имена методов `Метод_Сценарий_Ожидание`; доменные тесты чистые, время фиксируется константой `Now`.
- Интеграционные тесты — `WebApplicationFactory<Program>`, фабрики `XxxApiFactory`, `FakeCurrentUser`/`TestAuthHandler`.
- Каждому сервису — свой контейнер PostgreSQL: таблицы `outbox`/`inbox` одноимённы в разных схемах, вторая миграция в ту же БД падает.
- Контрактные тесты читают схемы из `contracts/` (копируется в output) и проверяют через JsonSchema.Net.

## Процесс

- Git flow: база — `dev`; ветки `feat|fix|docs|chore/<кратко>`; PR в `dev` (Что изменено / Зачем / Как проверить / Что затронуто), один approve; `main` — только релизы из `dev`.
- Коммиты: `тип(область): описание` на русском, типы `feat`, `fix`, `docs`, `refactor`, `test`, `chore`.
- Значимое архитектурное решение → новый ADR в `docs/architecture/decisions/` (нумерация сквозная) + запись в реестре. Изменение поведения → `docs/domain/business-rules.md`. Изменение БД → `.mmd` в `docs/diagrams/database/` + миграция.
- Секреты и ПДн не коммитить (`deploy/.env`, `appsettings.Local.json`, `secrets.json`).

## Definition of Done

1. `dotnet build ContractorSystem.slnx --configuration Release` без ошибок (предупреждения = ошибки).
2. `dotnet test ContractorSystem.slnx --no-build --configuration Release` — тесты проходят.
3. `dotnet format ContractorSystem.slnx --verify-no-changes --severity info` — чисто (CA1873 отключён намеренно).
4. Затронуты события/схемы → `node deploy/ci/check-schemas.mjs` и `generate-contracts.mjs && git diff --exit-code deploy/ci/contracts.yml`.
5. Затронут compose → `docker compose -f deploy/docker-compose.yml config -q` (с профилями `auth`, `mail`, `cache`).
6. Относительные ссылки в markdown существуют (CI: lychee `--offline`, исключая `docs/generated` и `node_modules`).
7. Затронут клиент (`src/Web`) → пройден ручной чек-лист из `src/Web/ContractorSystem.Web/README.md`.

## Serena

Semantic-инструменты Serena и его memories доступны в проекте: точка входа — `mem:core`
(файлы в `.serena/memories/`). После изменения конвенций — обновить memories и прогнать
`serena memories check`.
