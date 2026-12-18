using System.Text.Json.Serialization;

namespace Contracts.Events.WorkOrder;

/// <summary>
/// Тело события <c>SlaViolationDetected</c> v1: зафиксировано нарушение SLA.
/// </summary>
/// <remarks>
/// Схема — <c>contracts/dispatch/sla-violation-detected.schema.json</c>.
/// Значения — снапшот на момент обнаружения и в дальнейшем не пересчитываются.
/// </remarks>
public sealed record SlaViolationDetectedV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.SlaViolationDetected;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Идентификатор зафиксированного нарушения.</summary>
    [JsonPropertyName("violationId")]
    public required Guid ViolationId { get; init; }

    /// <summary>Идентификатор наряда.</summary>
    [JsonPropertyName("workOrderId")]
    public required Guid WorkOrderId { get; init; }

    /// <summary>Идентификатор интервала SLA, к которому относится нарушение.</summary>
    [JsonPropertyName("slaIntervalId")]
    public required Guid SlaIntervalId { get; init; }

    /// <summary>Организация, которой принадлежал интервал SLA.</summary>
    [JsonPropertyName("contractorId")]
    public required Guid ContractorId { get; init; }

    /// <summary>Тип нарушения: <c>Reaction</c> или <c>Resolution</c>.</summary>
    [JsonPropertyName("breachType")]
    public required string BreachType { get; init; }

    /// <summary>Пропущенный срок SLA.</summary>
    [JsonPropertyName("deadlineAt")]
    public required DateTimeOffset DeadlineAt { get; init; }

    /// <summary>Момент обнаружения нарушения сканером.</summary>
    [JsonPropertyName("detectedAt")]
    public required DateTimeOffset DetectedAt { get; init; }

    /// <summary>Целое число минут просрочки на момент обнаружения.</summary>
    [JsonPropertyName("overdueMinutes")]
    public required int OverdueMinutes { get; init; }
}
