using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Messaging;
using Contracts.Messaging.Outbox;
using DispatchService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Integration.Tests.Outbox;

/// <summary>
/// Проверяет, что событие попадает в Outbox в одной транзакции с бизнес-изменением.
/// </summary>
/// <remarks>
/// Гарантия из ADR-002: если транзакция откатилась, события нет; если зафиксирована — оно есть.
/// </remarks>
[Collection(PostgresCollection.Name)]
public sealed class OutboxWriterTests(PostgresFixture postgres) : IAsyncLifetime
{
    private DispatchDbContext _dbContext = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _dbContext = CreateContext();
        await _dbContext.Database.MigrateAsync(CancellationToken.None);
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
    }

    [Fact]
    public async Task Enqueue_SavesEventInSameTransaction()
    {
        var incidentId = Guid.CreateVersion7();
        var envelope = CreateEnvelope(incidentId);

        var writer = new OutboxWriter(_dbContext);
        writer.Enqueue(envelope, AggregateTypes.Incident, incidentId);

        await _dbContext.SaveChangesAsync(CancellationToken.None);

        var stored = await _dbContext.Outbox.SingleAsync(
            message => message.EventId == envelope.EventId,
            CancellationToken.None);

        Assert.Equal(AggregateTypes.Incident, stored.AggregateType);
        Assert.Equal(incidentId, stored.AggregateId);
        Assert.Equal(EventTypeNames.IncidentCreated, stored.EventType);
        Assert.Null(stored.PublishedAt);
        Assert.Equal(0, stored.Attempts);
    }

    [Fact]
    public async Task Enqueue_RolledBackTransaction_LeavesNoEvent()
    {
        var incidentId = Guid.CreateVersion7();
        var envelope = CreateEnvelope(incidentId);

        await using (var transaction = await _dbContext.Database.BeginTransactionAsync(CancellationToken.None))
        {
            var writer = new OutboxWriter(_dbContext);
            writer.Enqueue(envelope, AggregateTypes.Incident, incidentId);
            await _dbContext.SaveChangesAsync(CancellationToken.None);

            await transaction.RollbackAsync(CancellationToken.None);
        }

        _dbContext.ChangeTracker.Clear();

        var exists = await _dbContext.Outbox.AnyAsync(
            message => message.EventId == envelope.EventId,
            CancellationToken.None);

        Assert.False(exists);
    }

    [Fact]
    public async Task Enqueue_SameEventTwice_ViolatesUniqueEventId()
    {
        var incidentId = Guid.CreateVersion7();
        var envelope = CreateEnvelope(incidentId);

        await using var context = CreateContext();

        context.Outbox.Add(CreateMessage(envelope, incidentId));
        await context.SaveChangesAsync(CancellationToken.None);

        context.Outbox.Add(CreateMessage(envelope, incidentId));

        await Assert.ThrowsAsync<DbUpdateException>(
            () => context.SaveChangesAsync(CancellationToken.None));
    }

    private DispatchDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<DispatchDbContext>()
            .UseNpgsql(postgres.ConnectionString)
            .Options;

        return new DispatchDbContext(options);
    }

    private static EventEnvelope<IncidentCreatedV1> CreateEnvelope(Guid incidentId)
        => EventEnvelope<IncidentCreatedV1>.Create(
            new IncidentCreatedV1
            {
                IncidentId = incidentId,
                ReportId = Guid.CreateVersion7(),
                CategoryCode = "HEATING",
                Latitude = 55.75,
                Longitude = 37.61,
                RegisteredAt = DateTimeOffset.UtcNow,
            },
            correlationId: Guid.CreateVersion7());

    private static OutboxMessage CreateMessage(EventEnvelope<IncidentCreatedV1> envelope, Guid aggregateId)
        => new()
        {
            EventId = envelope.EventId,
            AggregateType = AggregateTypes.Incident,
            AggregateId = aggregateId,
            EventType = envelope.EventType,
            EventVersion = envelope.EventVersion,
            Payload = EventSerializer.Serialize(envelope),
            CreatedAt = envelope.OccurredAt,
        };
}
