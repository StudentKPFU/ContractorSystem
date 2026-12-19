using System.Text.Json.Serialization;

namespace Contracts.Events.Incident;

/// <summary>
/// Тело события <c>IncidentClosed</c> v1: инцидент закрыт.
/// </summary>
/// <remarks>
/// Схема — <c>contracts/incident/incident-closed.schema.json</c>. Событие публикуется
/// при подтверждении жителем и при истечении окна подтверждения.
/// </remarks>
public sealed record IncidentClosedV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.IncidentClosed;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Закрытый инцидент.</summary>
    [JsonPropertyName("incidentId")]
    public required Guid IncidentId { get; init; }

    /// <summary>Причина закрытия: <c>ResidentConfirmed</c> или <c>AutoTimeout</c>.</summary>
    [JsonPropertyName("closeReason")]
    public required string CloseReason { get; init; }

    /// <summary>Житель, подтвердивший устранение; для автозакрытия — <c>null</c>.</summary>
    [JsonPropertyName("closedBy")]
    public Guid? ClosedBy { get; init; }

    /// <summary>Момент закрытия инцидента.</summary>
    [JsonPropertyName("closedAt")]
    public required DateTimeOffset ClosedAt { get; init; }
}
