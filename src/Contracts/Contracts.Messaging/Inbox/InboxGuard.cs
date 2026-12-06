using Microsoft.EntityFrameworkCore;

namespace Contracts.Messaging.Inbox;

/// <summary>
/// Дедупликация через таблицу <c>inbox</c> того <see cref="DbContext"/>, к которому подключена
/// конфигурация <see cref="InboxMessageConfiguration"/>.
/// </summary>
/// <remarks>
/// Используется <c>INSERT ... ON CONFLICT DO NOTHING</c>, а не обычная вставка с перехватом
/// нарушения уникальности: в PostgreSQL ошибка переводит транзакцию в состояние <c>aborted</c>,
/// после чего сохранить эффект и закоммитить оффсет уже нельзя.
/// </remarks>
/// <typeparam name="TContext">Контекст базы сервиса.</typeparam>
/// <param name="dbContext">Контекст базы сервиса.</param>
public sealed class InboxGuard<TContext>(TContext dbContext) : IInboxGuard
    where TContext : DbContext
{
    /// <inheritdoc />
    public async Task<bool> TryProcessAsync(
        string consumerName,
        Guid eventId,
        string eventType,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(consumerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);

        var processedAt = DateTimeOffset.UtcNow;

        var affected = await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO inbox (consumer_name, event_id, event_type, processed_at)
             VALUES ({consumerName}, {eventId}, {eventType}, {processedAt})
             ON CONFLICT (consumer_name, event_id) DO NOTHING
             """,
            cancellationToken);

        return affected == 1;
    }
}
