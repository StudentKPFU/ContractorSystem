using Contracts.Events;

namespace Contracts.Messaging.Outbox;

/// <summary>
/// Определяет топик события по сгенерированному реестру контрактов.
/// </summary>
/// <remarks>
/// Топик задаётся атрибутом <see cref="EventContractAttribute"/> вместе с остальными метаданными
/// контракта. Сгенерированный реестр избавляет резолвер от отдельного ручного списка событий.
/// </remarks>
public sealed class EventTopicResolver : IEventTopicResolver
{
    /// <inheritdoc />
    public string Resolve(string eventType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);

        return EventContracts.FindTopic(eventType)
            ?? throw new InvalidOperationException(
                $"Для события '{eventType}' не зарегистрирован контракт с топиком Kafka.");
    }
}
