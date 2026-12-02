# ContractorSystem

Распределённая платформа диспетчеризации инцидентов «Умного города» и контроля SLA подрядных организаций.

## Назначение

Система принимает обращения жителей, регистрирует инциденты, автоматически определяет ответственную
организацию, выдаёт наряды, контролирует сроки и фиксирует нарушения для начисления штрафов.
Все значимые действия попадают в журнал аудита.

## Быстрый старт

1. Прочитайте [docs/README.md](docs/README.md) — оглавление документации.
2. Изучите [docs/domain/glossary.md](docs/domain/glossary.md) — единый язык проекта.
3. Посмотрите [docs/architecture/overview.md](docs/architecture/overview.md) — архитектура.
4. Проверьте [docs/domain/mvp-scope.md](docs/domain/mvp-scope.md) — что входит в MVP.

## Структура репозитория

```text
├── docs/              проектная документация и исходники схем
├── src/               исходный код сервисов (заполняется по мере реализации)
├── tests/             интеграционные и контрактные тесты
├── contracts/         контракты событий и API
└── deploy/            конфигурация локального запуска и деплоя
```

## Ключевые решения

| Решение | ADR |
|---|---|
| Kafka вместо RabbitMQ | [001](docs/architecture/decisions/001-kafka-instead-of-rabbitmq.md) |
| Outbox и Inbox | [002](docs/architecture/decisions/002-outbox-inbox.md) |
| Локальные проекции NSI | [003](docs/architecture/decisions/003-local-projection-nsi.md) |
| Приоритет объекта над зоной | [004](docs/architecture/decisions/004-object-responsibility-priority.md) |
| Incident не знает о Work Order | [006](docs/architecture/decisions/006-uncoupled-incident-and-workorder.md) |

Полный реестр — [docs/architecture/decisions/README.md](docs/architecture/decisions/README.md).

## Участие в разработке

См. [CONTRIBUTING.md](CONTRIBUTING.md).
