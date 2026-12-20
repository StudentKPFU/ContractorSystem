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
- Подтверждение или истечение окна закрывает соответствующий Incident через `IncidentClosed`. Отказ жителя оставляет его Incident открытым и публикует `ResidentDecisionReceived(Rejected)`; Dispatch сохраняет претензию и сразу создаёт новый наряд исходной организации на спорный инцидент с новым SLA.
- Новый наряд по претензии создаётся, только если активного дубликата нет; при наличии дубликата спорный инцидент привязывается к существующему наряду. Старый WorkOrder остаётся `Closed/Resolved`.
- Диспетчер рассматривает созданный наряд обычными `accept`/`reject`. Отказ переводит его в `ManualReview`, останавливает SLA и означает вид `ResidentDispute`. До решения мэрии новый наряд не создаётся.
- Закрытый WorkOrder не переоткрывается. `Rework` возвращает в `Assigned` текущий наряд на претензию, который ещё не был закрыт, и открывает на нём следующий интервал SLA.
- После закрытия `CurrentAssignment` возвращает последнее `Completed`-назначение.
- Решения мэрии:
  - `ContractorRejected` и `Other`: `ReassignContractor` закрывает старый WorkOrder с `Reassigned` и создаёт новый; `CancelIncident` закрывает старый с `Cancelled`; `Rework` и `ConfirmCompletion` не применяются.
- `ResidentDispute`: исходный старый WorkOrder уже `Closed/Resolved` и не перезакрывается. Текущий наряд на претензию находится в `ManualReview`. `Rework` возвращает его в `Assigned` с новым интервалом SLA; `ReassignContractor` закрывает его с `Reassigned` и создаёт новый наряд другой организации; `ConfirmCompletion` и `CancelIncident` закрывают текущий наряд с `Cancelled` и Incident с `AdminDecision`.

## Последствия

- W-10 публикует `WorkOrderClosed`, поэтому отдельная задача C-01 на закрытие наряда поглощается W-10; C-02 открывает окно по этому событию.
- Каталог и схемы обновляются: у `WorkOrderClosed` появляются `incidentIds`, `closedBy`, `attachmentIds`, `completionId`; `WorkOrderResolved` и `WorkOrderReopenedForRework` удаляются.
- `WorkOrderReassigned` не используется: переназначение закрывает старый наряд с `Reassigned`
  и создаёт новый. События решения — `WorkOrderClosed`, `WorkOrderAssigned` нового наряда и
  `ManualReviewDecisionRecorded`.
- C-04 фиксирует решение жителя в Incident Service. C-05 в Dispatch сразу сохраняет претензию и создаёт новый наряд либо привязывает инцидент к активному дубликату. Отказ диспетчера от наряда на претензию относится к C-07.
- Для ручного разбора Dispatch хранит отдельную запись `MANUAL_REVIEW`. Решение мэрии
  применяется ко всем текущим связям `WORK_ORDER_INCIDENT`; для `ResidentDispute` это
  наряд на претензию, а не исходный закрытый наряд.
