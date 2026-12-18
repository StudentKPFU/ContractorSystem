# Закрытие наряда и решение жителей

Статус: Принято
Дата: 2026-12-17

## Контекст

Проверка отчёта о выполнении должна одновременно закрыть наряд, остановить SLA и запустить решение жителей по каждому связанному инциденту. У наряда может быть primary и несколько duplicate-инцидентов, причём Incident Service не знает о WorkOrder и связях между инцидентами.

Ранее поток предполагал два события: `WorkOrderResolved` и `WorkOrderClosed`. Это дублировало переход и не давало одного носителя полной информации для duplicate-инцидентов.

## Решение

- W-10 accept переводит WorkOrder в `Closed` с `closeReason = Resolved`, назначение — в `Completed`, останавливает SLA и публикует одно `WorkOrderClosed`. `WorkOrderResolved` не публикуется.
- `WorkOrderClosed` несёт `workOrderId`, primary `incidentId`, полный `incidentIds` (primary + duplicate), `closedAt`, `closedBy`, `closeReason`, `attachmentIds` и `completionId`.
- Итоговые причины закрытия WorkOrder: `Resolved`, `Cancelled`, `Reassigned`. `AdminDecision` остаётся только причиной закрытия Incident.
- W-10 reject возвращает WorkOrder в `InProgress`, отчёт — в `Rejected`, назначение остаётся `Assigned`, SLA не сбрасывается; публикуется `WorkCompletionRejected`.
- Incident Service при `WorkOrderClosed/Resolved` открывает окно 7 дней каждому инциденту из `incidentIds`. Решения и окна по инцидентам независимы.
- Подтверждение или истечение окна закрывает соответствующий Incident через `IncidentClosed`. Отказ жителя оставляет его Incident открытым и создаёт новый WorkOrder по ADR-007; старый остаётся `Closed/Resolved`.
- `WorkOrderResolved` и `WorkOrderReopenedForRework` не используются. Возврат к работам — только новый WorkOrder.
- После закрытия `CurrentAssignment` возвращает последнее `Completed`-назначение.
- Решения мэрии:
  - `ContractorRejected` и `Other`: `ReassignContractor` закрывает старый WorkOrder с `Reassigned` и создаёт новый; `CancelIncident` закрывает старый с `Cancelled`; `Rework` и `ConfirmCompletion` не применяются.
  - `ResidentDispute`: старый WorkOrder уже `Closed/Resolved` и не перезакрывается. `Rework` и `ReassignContractor` создают новый WorkOrder с новым SLA; `ConfirmCompletion` и `CancelIncident` закрывают Incident с `AdminDecision`.

## Последствия

- W-10 публикует `WorkOrderClosed`, поэтому отдельная задача C-01 на закрытие наряда поглощается W-10; C-02 открывает окно по этому событию.
- Каталог и схемы обновляются: у `WorkOrderClosed` появляются `incidentIds`, `closedBy`, `attachmentIds`, `completionId`; `WorkOrderResolved` и `WorkOrderReopenedForRework` удаляются.
- Связь `WorkOrderReassigned` с ADR-012 и новый WorkOrder будет уточнена отдельно при реализации ручного разбора.
