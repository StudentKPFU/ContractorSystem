# Incident не знает о Work Order

Статус: Принято
Дата: 2026-12-02

## Контекст

Возник вопрос: должен ли Incident Service хранить `currentWorkOrderId`, `hasDuplicates`, `duplicateGroupSize`.

## Решение

- Incident Service **не знает** о нарядах. Все связи приходят событиями из Dispatch.
- Связь инцидентов с нарядами хранится в `WORK_ORDER_INCIDENT` (Dispatch).
- История переходов статусов инцидента ведётся в Audit через событие `IncidentStatusChanged`.

## Последствия

- Чистое разделение ответственности.
- Для отображения статуса наряда в интерфейсе инцидента — запрос к Dispatch через API Gateway.
- События должны быть полными: без `IncidentStatusChanged` теряется история.
