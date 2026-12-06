namespace Contracts.Messaging.Inbox;

/// <summary>
/// Факт обработки входящего события конкретной consumer group.
/// </summary>
/// <remarks>
/// Запись создаётся в той же транзакции, что и бизнес-эффект события (ADR-002).
/// Составной ключ <c>(consumerName, eventId)</c>: один и тот же топик читают несколько сервисов,
/// и каждый обрабатывает событие независимо.
/// </remarks>
public sealed class InboxMessage
{
    /// <summary>Имя consumer group: разные потребители одного события не мешают друг другу.</summary>
    public string ConsumerName { get; init; } = string.Empty;

    /// <summary>Идентификатор события из конверта.</summary>
    public Guid EventId { get; init; }

    /// <summary>Имя события из каталога. Для диагностики.</summary>
    public string EventType { get; init; } = string.Empty;

    /// <summary>Момент обработки события.</summary>
    public DateTimeOffset ProcessedAt { get; init; }
}
