using System.Text.Json.Serialization;

namespace Contracts.Events.WorkOrder;

/// <summary>
/// Тело события <c>WorkOrderAssignedToWholeCrew</c> v1: наряд назначен всей бригаде.
/// </summary>
/// <remarks>
/// Схема — <c>contracts/dispatch/work-order-assigned-to-whole-crew.schema.json</c>.
/// <see cref="WorkerIds"/> включает <see cref="ForemanId"/>.
/// </remarks>
public sealed record WorkOrderAssignedToWholeCrewV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.WorkOrderAssignedToWholeCrew;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Идентификатор наряда.</summary>
    [JsonPropertyName("workOrderId")]
    public required Guid WorkOrderId { get; init; }

    /// <summary>Ответственная организация.</summary>
    [JsonPropertyName("contractorId")]
    public required Guid ContractorId { get; init; }

    /// <summary>Назначенная бригада.</summary>
    [JsonPropertyName("teamId")]
    public required Guid TeamId { get; init; }

    /// <summary>Штатный бригадир.</summary>
    [JsonPropertyName("foremanId")]
    public required Guid ForemanId { get; init; }

    /// <summary>Все активные исполнители бригады, включая бригадира.</summary>
    [JsonPropertyName("workerIds")]
    public IReadOnlyList<Guid> WorkerIds { get; init; } = [];

    /// <summary>Момент назначения.</summary>
    [JsonPropertyName("assignedAt")]
    public required DateTimeOffset AssignedAt { get; init; }
}
