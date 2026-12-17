using System.Text.Json.Serialization;

namespace Contracts.Events.WorkOrder;

/// <summary>
/// Тело события <c>WorkOrderAssignedToWorker</c> v1: наряд назначен одному исполнителю.
/// </summary>
/// <remarks>
/// Схема — <c>contracts/dispatch/work-order-assigned-to-worker.schema.json</c>.
/// Назначение выполняется только внутри организации, которой принадлежит наряд.
/// </remarks>
public sealed record WorkOrderAssignedToWorkerV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.WorkOrderAssignedToWorker;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Идентификатор наряда.</summary>
    [JsonPropertyName("workOrderId")]
    public required Guid WorkOrderId { get; init; }

    /// <summary>Ответственная организация.</summary>
    [JsonPropertyName("contractorId")]
    public required Guid ContractorId { get; init; }

    /// <summary>Назначенный исполнитель.</summary>
    [JsonPropertyName("workerId")]
    public required Guid WorkerId { get; init; }

    /// <summary>Бригада исполнителя, если она известна.</summary>
    [JsonPropertyName("teamId")]
    public Guid? TeamId { get; init; }

    /// <summary>Момент назначения.</summary>
    [JsonPropertyName("assignedAt")]
    public required DateTimeOffset AssignedAt { get; init; }
}
