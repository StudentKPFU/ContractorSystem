using Contracts.Events;
using Microsoft.EntityFrameworkCore;

namespace Contracts.Messaging.Outbox;

/// <summary>
/// Записывает события в Outbox того <see cref="DbContext"/>, к которому подключена конфигурация
/// <see cref="OutboxMessageConfiguration"/>.
/// </summary>
/// <remarks>
/// Регистрируется как scoped и работает с контекстом сервиса: метод не вызывает <c>SaveChanges</c>,
/// поэтому событие сохраняется в одной транзакции с бизнес-изменением (ADR-002).
/// </remarks>
/// <param name="dbContext">Контекст сервиса, владеющий базой с таблицей <c>outbox</c>.</param>
public sealed class OutboxWriter(DbContext dbContext) : IOutboxWriter
{
    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">
    /// Событие с таким <c>eventId</c> уже добавлено в контекст: повторная запись создала бы
    /// нарушение уникального индекса при сохранении.
    /// </exception>
    public void Enqueue<TPayload>(EventEnvelope<TPayload> envelope, string aggregateType, string aggregateId)
        where TPayload : class, IEventContract
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentException.ThrowIfNullOrWhiteSpace(aggregateType);
        ArgumentException.ThrowIfNullOrWhiteSpace(aggregateId);

        var outbox = dbContext.Set<OutboxMessage>();

        var duplicate = outbox.Local.Any(message => message.EventId == envelope.EventId);
        if (duplicate)
        {
            throw new InvalidOperationException(
                $"Событие {envelope.EventId} типа {envelope.EventType} уже добавлено в Outbox. " +
                "Создайте новый конверт через EventEnvelope.Create вместо повторной записи того же.");
        }

        outbox.Add(new OutboxMessage
        {
            EventId = envelope.EventId,
            AggregateType = aggregateType,
            AggregateId = aggregateId,
            EventType = envelope.EventType,
            EventVersion = envelope.EventVersion,
            Payload = EventSerializer.Serialize(envelope),
            Attempts = 0,
            CreatedAt = DateTimeOffset.UtcNow,
        });
    }
}
