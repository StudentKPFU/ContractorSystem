using System.Text.Json.Serialization;

namespace Contracts.Events.WorkOrder;

/// <summary>
/// Тело события <c>WorkOrderRejectedByContractor</c> v1: организация отклонила наряд.
/// </summary>
/// <remarks>
/// Схема — <c>contracts/dispatch/work-order-rejected-by-contractor.schema.json</c>.
/// Текущий интервал SLA останавливается при переходе наряда в ручной разбор.
/// </remarks>
public sealed record WorkOrderRejectedByContractorV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.WorkOrderRejectedByContractor;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Идентификатор наряда.</summary>
    [JsonPropertyName("workOrderId")]
    public required Guid WorkOrderId { get; init; }

    /// <summary>Ответственная организация.</summary>
    [JsonPropertyName("contractorId")]
    public required Guid ContractorId { get; init; }

    /// <summary>Сотрудник, отклонивший наряд.</summary>
    [JsonPropertyName("rejectedBy")]
    public required Guid RejectedBy { get; init; }

    /// <summary>Причина отказа.</summary>
    [JsonPropertyName("reason")]
    public required string Reason { get; init; }

    /// <summary>Момент отказа.</summary>
    [JsonPropertyName("rejectedAt")]
    public required DateTimeOffset RejectedAt { get; init; }
}
