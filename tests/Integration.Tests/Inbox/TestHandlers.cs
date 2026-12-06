using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Messaging.Kafka;
using Contracts.Messaging.Outbox;
using DispatchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Integration.Tests.Inbox;

/// <summary>
/// Таблица-маркер: фиксирует, что обработчик действительно выполнился.
/// </summary>
/// <remarks>
/// Таблица не входит в модель EF Core: DDL создаёт сам тест, а обработчики пишут в неё
/// обычным SQL внутри транзакции потребителя. Так видно не только результат, но и откат.
/// </remarks>
internal static class HandledEvents
{
    /// <summary>DDL таблицы-маркера.</summary>
    public const string CreateSql =
        "create table if not exists handled_events (event_id uuid primary key, handled_at timestamptz not null)";

    /// <summary>Пишет отметку о выполнении обработчика.</summary>
    public static Task<int> RecordAsync(DbContext dbContext, Guid eventId, CancellationToken cancellationToken)
        => dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into handled_events (event_id, handled_at) values ({eventId}, {DateTimeOffset.UtcNow})",
            cancellationToken);
}

/// <summary>
/// Обработчик, который только фиксирует выполнение.
/// </summary>
internal sealed class RecordingEventHandler(DispatchDbContext dbContext) : IEventHandler<IncidentCreatedV1>
{
    /// <inheritdoc />
    public Task HandleAsync(EventEnvelope<IncidentCreatedV1> envelope, CancellationToken cancellationToken)
        => HandledEvents.RecordAsync(dbContext, envelope.EventId, cancellationToken);
}

/// <summary>
/// Обработчик, который падает после записи отметки: проверяет откат транзакции.
/// </summary>
internal sealed class FailingEventHandler(DispatchDbContext dbContext) : IEventHandler<IncidentCreatedV1>
{
    /// <inheritdoc />
    public async Task HandleAsync(EventEnvelope<IncidentCreatedV1> envelope, CancellationToken cancellationToken)
    {
        await HandledEvents.RecordAsync(dbContext, envelope.EventId, cancellationToken);

        throw new InvalidOperationException("Тестовая ошибка обработчика.");
    }
}

/// <summary>
/// Подменяет маршрутизацию «событие → топик» фиксированным топиком теста.
/// </summary>
internal sealed class FixedTopicResolver(string topic) : IEventTopicResolver
{
    /// <inheritdoc />
    public string Resolve(string eventType) => topic;
}
