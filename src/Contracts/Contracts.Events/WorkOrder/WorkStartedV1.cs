using System.Text.Json.Serialization;

namespace Contracts.Events.WorkOrder;

/// <summary>
/// Тело события <c>WorkStarted</c> v1: работы по наряду начаты.
/// </summary>
/// <remarks>
/// Схема — <c>contracts/dispatch/work-started.schema.json</c>.
/// Для одиночного назначения <see cref="WorkerIds"/> отсутствует; для группового содержит весь состав.
/// </remarks>
public sealed record WorkStartedV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.WorkStarted;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Идентификатор наряда.</summary>
    [JsonPropertyName("workOrderId")]
    public required Guid WorkOrderId { get; init; }

    /// <summary>Сотрудник, начавший работы.</summary>
    [JsonPropertyName("startedBy")]
    public required Guid StartedBy { get; init; }

    /// <summary>Состав группы при групповом старте; <c>null</c> для одиночного исполнителя.</summary>
    [JsonPropertyName("workerIds")]
    public IReadOnlyList<Guid>? WorkerIds { get; init; }

    /// <summary>Момент начала работ.</summary>
    [JsonPropertyName("startedAt")]
    public required DateTimeOffset StartedAt { get; init; }
}
