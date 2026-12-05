using System.Text.Json.Serialization;

namespace Contracts.Events;

/// <summary>
/// Общий конверт интеграционного события платформы.
/// </summary>
/// <typeparam name="TPayload">Тело события — контракт из каталога событий.</typeparam>
/// <remarks>
/// Схема — <c>contracts/event-envelope.schema.json</c>: набор полей фиксирован
/// (<c>additionalProperties: false</c>), обязательные поля помечены <c>required</c>,
/// поэтому десериализация не пропустит событие без <c>eventId</c> или <c>correlationId</c>.
/// </remarks>
public sealed record EventEnvelope<TPayload>
    where TPayload : class, IEventContract
{
    /// <summary>
    /// Уникальный идентификатор события: ключ идемпотентности для Inbox потребителя.
    /// Генерируется при создании конверта и переносится в Outbox без изменений.
    /// </summary>
    [JsonPropertyName("eventId")]
    public required Guid EventId { get; init; }

    /// <summary>Имя события из каталога.</summary>
    [JsonPropertyName("eventType")]
    public required string EventType { get; init; }

    /// <summary>Версия контракта события.</summary>
    [JsonPropertyName("eventVersion")]
    public required int EventVersion { get; init; }

    /// <summary>Бизнес-время события.</summary>
    [JsonPropertyName("occurredAt")]
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>Сквозная цепочка обработки.</summary>
    [JsonPropertyName("correlationId")]
    public required Guid CorrelationId { get; init; }

    /// <summary>Идентификатор события-причины.</summary>
    [JsonPropertyName("causationId")]
    public Guid? CausationId { get; init; }

    /// <summary>Инициатор действия. Для системных событий не заполняется.</summary>
    [JsonPropertyName("actorId")]
    public Guid? ActorId { get; init; }

    /// <summary>Роль инициатора на момент действия.</summary>
    [JsonPropertyName("actorRole")]
    public string? ActorRole { get; init; }

    /// <summary>Организация, к которой относится событие.</summary>
    [JsonPropertyName("tenantId")]
    public Guid? TenantId { get; init; }

    /// <summary>Тело события.</summary>
    [JsonPropertyName("payload")]
    public required TPayload Payload { get; init; }

    /// <summary>
    /// Создаёт конверт с типом и версией, взятыми из контракта тела события.
    /// </summary>
    /// <param name="payload">Тело события.</param>
    /// <param name="correlationId">Идентификатор сквозной цепочки обработки.</param>
    /// <param name="occurredAt">Бизнес-время события. По умолчанию — текущий момент.</param>
    /// <returns>Заполненный конверт. Необязательные поля задаются через <c>with</c>.</returns>
    public static EventEnvelope<TPayload> Create(
        TPayload payload,
        Guid correlationId,
        DateTimeOffset? occurredAt = null)
        => new()
        {
            EventId = Guid.CreateVersion7(),
            EventType = TPayload.EventType,
            EventVersion = TPayload.EventVersion,
            OccurredAt = occurredAt ?? DateTimeOffset.UtcNow,
            CorrelationId = correlationId,
            Payload = payload,
        };
}
