using System.Text.Json.Serialization;

namespace Contracts.Events.WorkOrder;

/// <summary>
/// Снимок интервала SLA в событии <c>WorkOrderAssigned</c>.
/// </summary>
public sealed record WorkOrderSlaIntervalV1
{
    /// <summary>Номер интервала в рамках наряда.</summary>
    [JsonPropertyName("intervalIndex")]
    public required int IntervalIndex { get; init; }

    /// <summary>Идентификатор норматива SLA из NSI.</summary>
    [JsonPropertyName("slaRuleId")]
    public required Guid SlaRuleId { get; init; }

    /// <summary>Срок реакции.</summary>
    [JsonPropertyName("reactionDeadline")]
    public required DateTimeOffset ReactionDeadline { get; init; }

    /// <summary>Срок устранения.</summary>
    [JsonPropertyName("resolutionDeadline")]
    public required DateTimeOffset ResolutionDeadline { get; init; }
}
