using Contracts.Events;

namespace Contracts.Messaging.Kafka;

/// <summary>
/// Связывает имя события с типизированным обработчиком.
/// </summary>
/// <typeparam name="TPayload">Контракт тела события.</typeparam>
/// <param name="handler">Обработчик события.</param>
public sealed class EventHandlerAdapter<TPayload>(IEventHandler<TPayload> handler) : IEventHandlerAdapter
    where TPayload : class, IEventContract
{
    /// <inheritdoc />
    public string EventType => TPayload.EventType;

    /// <inheritdoc />
    public Task HandleAsync(string json, CancellationToken cancellationToken)
        => handler.HandleAsync(EventSerializer.Deserialize<EventEnvelope<TPayload>>(json), cancellationToken);
}
