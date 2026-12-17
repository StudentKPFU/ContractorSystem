using System.Text.Json.Serialization;

namespace Contracts.Events.WorkOrder;

/// <summary>
/// Тело события <c>WorkCompletionRejected</c> v1: диспетчер отклонил отчёт о выполнении.
/// </summary>
/// <remarks>
/// Схема — <c>contracts/dispatch/work-completion-rejected.schema.json</c>.
/// Работы возвращаются исполнителям, SLA не сбрасывается.
/// </remarks>
public sealed record WorkCompletionRejectedV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.WorkCompletionRejected;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Идентификатор наряда.</summary>
    [JsonPropertyName("workOrderId")]
    public required Guid WorkOrderId { get; init; }

    /// <summary>Диспетчер, проверивший отчёт.</summary>
    [JsonPropertyName("reviewedBy")]
    public required Guid ReviewedBy { get; init; }

    /// <summary>Причина отклонения.</summary>
    [JsonPropertyName("comments")]
    public required string Comments { get; init; }

    /// <summary>Момент проверки.</summary>
    [JsonPropertyName("reviewedAt")]
    public required DateTimeOffset ReviewedAt { get; init; }
}
