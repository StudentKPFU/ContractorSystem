namespace Contracts.Messaging.Outbox;

/// <summary>
/// Имена служебных топиков.
/// </summary>
/// <remarks>
/// Событие попадает в DLQ, когда исчерпаны попытки публикации: это означает не временную
/// недоступность брокера, а ошибку в данных или конфигурации. Сообщения видны в Kafka UI,
/// разбираются вручную и не блокируют очередь.
/// </remarks>
public static class DeadLetterTopics
{
    /// <summary>Суффикс DLQ-топика: <c>{topic}.dlq</c>.</summary>
    public const string Suffix = ".dlq";

    /// <summary>Возвращает DLQ-топик для основного топика.</summary>
    /// <param name="topic">Топик события.</param>
    /// <returns>Имя DLQ-топика.</returns>
    public static string For(string topic)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        return topic + Suffix;
    }
}
