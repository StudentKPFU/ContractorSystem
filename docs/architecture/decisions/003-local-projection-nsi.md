# Локальные версионированные проекции NSI

Статус: Принято
Дата: 2026-12-02

## Контекст

Dispatch при маршрутизации нуждается в зонах обслуживания, нормативах и составе бригад. Синхронный вызов NSI делает доступность Dispatch зависимой от NSI.

## Решение

- Dispatch хранит **локальные проекции** справочников NSI — по таблице на справочник с суффиксом `_projection`: `city_projection`, `organization_projection`, `category_projection`, `asset_kind_projection`, `street_projection`, `facility_projection`, `facility_address_projection`, `facility_responsibility_projection`, `sla_rule_projection`, `team_projection`, `worker_projection`, `team_member_projection`; состояние синхронизации — в `projection_state`.
- NSI публикует `CatalogVersionPublished`; Dispatch забирает снимок версии по gRPC (`nsi.v1.CatalogService`: версия — unary, снимок — server streaming партиями).
- Каждая проекция содержит `projectionVersion` и `syncedAt`.
- Наряд фиксирует `projectionVersion`, по которой принято решение.

## Последствия

- Маршрутизация не зависит от доступности NSI.
- Данные могут быть устаревшими; это принимается как компромисс.
- Нужна синхронизация: полный снимок при старте, инкремент — по версии.
