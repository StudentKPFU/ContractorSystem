namespace Contracts.Messaging.Inbox;

/// <summary>
/// Дедупликация входящих событий по <c>eventId</c>.
/// </summary>
public interface IInboxGuard
{
    /// <summary>
    /// Пытается отметить событие как обработанное.
    /// </summary>
    /// <param name="consumerName">Имя consumer group.</param>
    /// <param name="eventId">Идентификатор события из конверта.</param>
    /// <param name="eventType">Имя события для диагностики.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>
    /// <c>true</c> — событие новое и отмечено обработанным, можно выполнять обработчик;
    /// <c>false</c> — событие уже обрабатывалось этой группой, эффект повторять нельзя.
    /// </returns>
    /// <remarks>
    /// Метод должен вызываться внутри транзакции обработчика: если эффект откатится,
    /// откатится и отметка, и повторная доставка снова применит событие.
    /// </remarks>
    Task<bool> TryProcessAsync(
        string consumerName,
        Guid eventId,
        string eventType,
        CancellationToken cancellationToken);
}
