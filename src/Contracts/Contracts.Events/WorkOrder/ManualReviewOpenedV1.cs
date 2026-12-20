using System.Text.Json.Serialization;

namespace Contracts.Events.WorkOrder;

/// <summary>Тело события <c>ManualReviewOpened</c> v1: наряд передан на ручной разбор мэрии.</summary>
public sealed record ManualReviewOpenedV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.ManualReviewOpened;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Идентификатор ручного разбора.</summary>
    [JsonPropertyName("manualReviewId")]
    public required Guid ManualReviewId { get; init; }

    /// <summary>Наряд, требующий решения.</summary>
    [JsonPropertyName("workOrderId")]
    public required Guid WorkOrderId { get; init; }

    /// <summary>Основной инцидент разбора.</summary>
    [JsonPropertyName("incidentId")]
    public required Guid IncidentId { get; init; }

    /// <summary>Вид разбора.</summary>
    [JsonPropertyName("kind")]
    public required string Kind { get; init; }

    /// <summary>Причина открытия разбора.</summary>
    [JsonPropertyName("reason")]
    public required string Reason { get; init; }

    /// <summary>Момент открытия разбора.</summary>
    [JsonPropertyName("createdAt")]
    public required DateTimeOffset CreatedAt { get; init; }
}
