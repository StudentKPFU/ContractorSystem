namespace Contracts.Messaging.Outbox;

/// <summary>
/// Имена служебных топиков.
/// </summary>
/// <remarks>
/// Событие попадает в DLQ, когда исчерпаны попытки публикации: это означает не временную
/// недоступность брокера, а ошибку в данных или конфигурации. Сообщения видны в Kafka UI,
/// разбираются вручную и не блокируют очередь. Список служебных топиков есть в каталоге событий
/// и создаётся тем же init-контейнером, что и остальные.
/// </remarks>
public static class DeadLetterTopics
{
    /// <summary>Суффикс DLQ-топика: <c>{topic}.dlq</c>.</summary>
    public const string Suffix = ".dlq";

    /// <summary>
    /// DLQ для событий, у которых не удалось определить топик: например, для события,
    /// которого нет в <see cref="EventTopicResolver"/>. Такой случай тоже должен быть виден в Kafka,
    /// а не теряться.
    /// </summary>
    public const string Fallback = "outbox.dlq";

    /// <summary>Возвращает DLQ-топик для основного топика.</summary>
    /// <param name="topic">Топик события.</param>
    /// <returns>Имя DLQ-топика.</returns>
    public static string For(string topic)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        return topic + Suffix;
    }
}
