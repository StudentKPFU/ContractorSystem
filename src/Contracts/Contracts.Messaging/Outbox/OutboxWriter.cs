using Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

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
    public void Enqueue<TPayload>(EventEnvelope<TPayload> envelope, string aggregateType, Guid aggregateId)
        where TPayload : class, IEventContract
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentException.ThrowIfNullOrWhiteSpace(aggregateType);

        dbContext.Set<OutboxMessage>().Add(new OutboxMessage
        {
            EventId = envelope.EventId,
            AggregateType = aggregateType,
            AggregateId = aggregateId,
            EventType = envelope.EventType,
            EventVersion = envelope.EventVersion,
            Payload = EventSerializer.Serialize(envelope),
            Attempts = 0,
            CreatedAt = envelope.OccurredAt,
        });
    }
}
