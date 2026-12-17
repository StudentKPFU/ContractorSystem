using System.Text.Json.Serialization;

namespace Contracts.Events.WorkOrder;

/// <summary>
/// Тело события <c>WorkOrderClosed</c> v1: наряд закрыт.
/// </summary>
/// <remarks>
/// Схема — <c>contracts/dispatch/work-order-closed.schema.json</c>.
/// Событие несёт все связанные инциденты, включая duplicate, и доказательства принятой работы.
/// </remarks>
public sealed record WorkOrderClosedV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.WorkOrderClosed;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Идентификатор наряда.</summary>
    [JsonPropertyName("workOrderId")]
    public required Guid WorkOrderId { get; init; }

    /// <summary>Первый инцидент наряда.</summary>
    [JsonPropertyName("incidentId")]
    public required Guid IncidentId { get; init; }

    /// <summary>Все связанные инциденты: primary и duplicate.</summary>
    [JsonPropertyName("incidentIds")]
    public required IReadOnlyList<Guid> IncidentIds { get; init; }

    /// <summary>Момент закрытия наряда.</summary>
    [JsonPropertyName("closedAt")]
    public required DateTimeOffset ClosedAt { get; init; }

    /// <summary>Кто закрыл наряд; <c>null</c> для системного закрытия.</summary>
    [JsonPropertyName("closedBy")]
    public Guid? ClosedBy { get; init; }

    /// <summary>Причина закрытия: Resolved | Cancelled | Reassigned.</summary>
    [JsonPropertyName("closeReason")]
    public required string CloseReason { get; init; }

    /// <summary>Доказательства принятого отчёта; пусто для не-Resolved закрытий.</summary>
    [JsonPropertyName("attachmentIds")]
    public required IReadOnlyList<Guid> AttachmentIds { get; init; }

    /// <summary>Принятый отчёт, если закрытие связано с ним.</summary>
    [JsonPropertyName("completionId")]
    public Guid? CompletionId { get; init; }
}
