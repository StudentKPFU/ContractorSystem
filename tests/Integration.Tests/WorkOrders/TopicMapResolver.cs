using Contracts.Messaging.Outbox;

namespace Integration.Tests.WorkOrders;

/// <summary>
/// Подменяет маршрутизацию «событие → топик» картой, чтобы каждый тест работал в своих топиках.
/// </summary>
internal sealed class TopicMapResolver(IReadOnlyDictionary<string, string> topicsByEvent) : IEventTopicResolver
{
    /// <inheritdoc />
    public string Resolve(string eventType)
        => topicsByEvent.TryGetValue(eventType, out var topic)
            ? topic
            : throw new InvalidOperationException($"Для события '{eventType}' не задан тестовый топик.");
}
