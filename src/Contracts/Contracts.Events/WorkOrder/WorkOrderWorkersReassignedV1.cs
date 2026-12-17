using System.Text.Json.Serialization;

namespace Contracts.Events.WorkOrder;

/// <summary>
/// Тело события <c>WorkOrderWorkersReassigned</c> v1: диспетчер изменил состав исполнителей наряда.
/// </summary>
/// <remarks>
/// Схема — <c>contracts/dispatch/work-order-workers-reassigned.schema.json</c>.
/// <see cref="WorkerIds"/> включает главного/бригадира, если он есть.
/// Для whole-crew <see cref="LeadWorkerId"/> содержит штатного бригадира.
/// </remarks>
public sealed record WorkOrderWorkersReassignedV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.WorkOrderWorkersReassigned;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Идентификатор наряда.</summary>
    [JsonPropertyName("workOrderId")]
    public required Guid WorkOrderId { get; init; }

    /// <summary>Новый состав исполнителей, включая главного/бригадира.</summary>
    [JsonPropertyName("workerIds")]
    public required IReadOnlyList<Guid> WorkerIds { get; init; }

    /// <summary>Главный группы или штатный бригадир; <c>null</c> для одиночного исполнителя.</summary>
    [JsonPropertyName("leadWorkerId")]
    public Guid? LeadWorkerId { get; init; }

    /// <summary>Бригада, если состав назначен по бригаде.</summary>
    [JsonPropertyName("teamId")]
    public Guid? TeamId { get; init; }

    /// <summary>Момент переназначения.</summary>
    [JsonPropertyName("reassignedAt")]
    public required DateTimeOffset ReassignedAt { get; init; }
}
