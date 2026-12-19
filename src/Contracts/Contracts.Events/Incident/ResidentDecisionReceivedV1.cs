using System.Text.Json.Serialization;

namespace Contracts.Events.Incident;

/// <summary>
/// Тело события <c>ResidentDecisionReceived</c> v1: житель заявил претензию.
/// </summary>
/// <remarks>
/// Схема — <c>contracts/incident/resident-decision-received.schema.json</c>.
/// Подтверждение публикуется отдельным событием <c>IncidentClosed</c> и сюда не попадает.
/// </remarks>
public sealed record ResidentDecisionReceivedV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.ResidentDecisionReceived;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Инцидент, по которому принято решение.</summary>
    [JsonPropertyName("incidentId")]
    public required Guid IncidentId { get; init; }

    /// <summary>Исходный наряд, результат которого отклонён.</summary>
    [JsonPropertyName("sourceWorkOrderId")]
    public required Guid SourceWorkOrderId { get; init; }

    /// <summary>Житель, заявивший претензию.</summary>
    [JsonPropertyName("residentId")]
    public required Guid ResidentId { get; init; }

    /// <summary>Решение жителя: для события претензии — <c>Rejected</c>.</summary>
    [JsonPropertyName("decision")]
    public required string Decision { get; init; }

    /// <summary>Комментарий к претензии.</summary>
    [JsonPropertyName("comment")]
    public string? Comment { get; init; }

    /// <summary>Момент решения жителя.</summary>
    [JsonPropertyName("decidedAt")]
    public required DateTimeOffset DecidedAt { get; init; }
}
