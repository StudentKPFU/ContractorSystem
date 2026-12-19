namespace DispatchService.Application.Incidents;

/// <summary>
/// Результат разрешения дубликата: наряд, к которому нужно привязать инцидент.
/// </summary>
/// <param name="WorkOrderId">Идентификатор подходящего наряда.</param>
/// <param name="Reason">Причина совпадения для журнала и снимка связи.</param>
public sealed record WorkOrderDuplicateMatch(Guid WorkOrderId, string Reason);
