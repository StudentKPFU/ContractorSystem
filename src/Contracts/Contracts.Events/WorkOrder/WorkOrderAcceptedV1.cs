using System.Text.Json.Serialization;

namespace Contracts.Events.WorkOrder;

/// <summary>
/// Тело события <c>WorkOrderAccepted</c> v1: организация приняла наряд.
/// </summary>
/// <remarks>
/// Схема — <c>contracts/dispatch/work-order-accepted.schema.json</c>. Первый интервал SLA
/// не сбрасывается: событие фиксирует только факт принятия и его автора.
/// </remarks>
[EventContract("WorkOrderAccepted", 1, Topics.WorkOrderEvents, "WorkOrder")]
public sealed partial record WorkOrderAcceptedV1 : IEventContract
{
    /// <summary>Идентификатор наряда.</summary>
    [JsonPropertyName("workOrderId")]
    public required Guid WorkOrderId { get; init; }

    /// <summary>Ответственная организация.</summary>
    [JsonPropertyName("contractorId")]
    public required Guid ContractorId { get; init; }

    /// <summary>Сотрудник, принявший наряд.</summary>
    [JsonPropertyName("acceptedBy")]
    public required Guid AcceptedBy { get; init; }

    /// <summary>Момент принятия.</summary>
    [JsonPropertyName("acceptedAt")]
    public required DateTimeOffset AcceptedAt { get; init; }
}
