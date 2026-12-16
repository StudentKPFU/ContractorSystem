using System.Text.Json.Serialization;

namespace Contracts.Events.WorkOrder;

/// <summary>
/// Тело события <c>WorkOrderAssignedToTeamMembers</c> v1: назначена часть бригады с главным.
/// </summary>
/// <remarks>
/// Схема — <c>contracts/dispatch/work-order-assigned-to-team-members.schema.json</c>.
/// <see cref="WorkerIds"/> включает <see cref="LeadWorkerId"/>.
/// </remarks>
public sealed record WorkOrderAssignedToTeamMembersV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.WorkOrderAssignedToTeamMembers;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Идентификатор наряда.</summary>
    [JsonPropertyName("workOrderId")]
    public required Guid WorkOrderId { get; init; }

    /// <summary>Ответственная организация.</summary>
    [JsonPropertyName("contractorId")]
    public required Guid ContractorId { get; init; }

    /// <summary>Бригада, из которой назначены исполнители.</summary>
    [JsonPropertyName("teamId")]
    public required Guid TeamId { get; init; }

    /// <summary>Назначенные исполнители, включая главного.</summary>
    [JsonPropertyName("workerIds")]
    public IReadOnlyList<Guid> WorkerIds { get; init; } = [];

    /// <summary>Главный назначенной группы.</summary>
    [JsonPropertyName("leadWorkerId")]
    public required Guid LeadWorkerId { get; init; }

    /// <summary>Момент назначения.</summary>
    [JsonPropertyName("assignedAt")]
    public required DateTimeOffset AssignedAt { get; init; }
}
