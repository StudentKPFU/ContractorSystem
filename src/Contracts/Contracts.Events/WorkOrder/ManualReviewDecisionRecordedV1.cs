using System.Text.Json.Serialization;

namespace Contracts.Events.WorkOrder;

/// <summary>Тело события <c>ManualReviewDecisionRecorded</c> v1: мэрия приняла решение по разбору.</summary>
public sealed record ManualReviewDecisionRecordedV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.ManualReviewDecisionRecorded;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Идентификатор ручного разбора.</summary>
    [JsonPropertyName("manualReviewId")]
    public required Guid ManualReviewId { get; init; }

    /// <summary>Рассмотренный наряд.</summary>
    [JsonPropertyName("workOrderId")]
    public required Guid WorkOrderId { get; init; }

    /// <summary>Все инциденты, которых касается решение на момент его принятия.</summary>
    [JsonPropertyName("incidentIds")]
    public required IReadOnlyList<Guid> IncidentIds { get; init; }

    /// <summary>Вид разбора.</summary>
    [JsonPropertyName("kind")]
    public required string Kind { get; init; }

    /// <summary>Принятое решение.</summary>
    [JsonPropertyName("decision")]
    public required string Decision { get; init; }

    /// <summary>Обоснование решения.</summary>
    [JsonPropertyName("decisionReason")]
    public required string DecisionReason { get; init; }

    /// <summary>Новая организация при переназначении.</summary>
    [JsonPropertyName("newContractorId")]
    public Guid? NewContractorId { get; init; }

    /// <summary>Наряд, в котором продолжается работа; отсутствует при закрытии.</summary>
    [JsonPropertyName("resultWorkOrderId")]
    public Guid? ResultWorkOrderId { get; init; }

    /// <summary>Кто принял решение.</summary>
    [JsonPropertyName("decidedBy")]
    public required Guid DecidedBy { get; init; }

    /// <summary>Момент решения.</summary>
    [JsonPropertyName("decidedAt")]
    public required DateTimeOffset DecidedAt { get; init; }
}
