using Contracts.Events;
using Contracts.Events.Incident;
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
        writer.Enqueue(envelope, AggregateTypes.Incident, incidentId.ToString());

        await _dbContext.SaveChangesAsync(CancellationToken.None);

        var stored = await _dbContext.Outbox.SingleAsync(
            message => message.EventId == envelope.EventId,
            CancellationToken.None);

        Assert.Equal(AggregateTypes.Incident, stored.AggregateType);
        Assert.Equal(incidentId.ToString(), stored.AggregateId);
        Assert.Equal(EventTypeNames.IncidentCreated, stored.EventType);
        Assert.Null(stored.PublishedAt);
        Assert.Equal(0, stored.Attempts);
    }

    [Fact]
    public async Task Enqueue_AcceptsNonUuidPartitionKey()
    {
        // События NSI ключуются по имени справочника: ключ партиции не обязан быть uuid.
        var envelope = CreateEnvelope(Guid.CreateVersion7());

        var writer = new OutboxWriter(_dbContext);
        writer.Enqueue(envelope, AggregateTypes.CatalogScope, "Cities");

        await _dbContext.SaveChangesAsync(CancellationToken.None);

        var stored = await _dbContext.Outbox.SingleAsync(
            message => message.EventId == envelope.EventId,
            CancellationToken.None);

        Assert.Equal(AggregateTypes.CatalogScope, stored.AggregateType);
        Assert.Equal("Cities", stored.AggregateId);
    }

    [Fact]
    public async Task Enqueue_RolledBackTransaction_LeavesNoEvent()
    {
        var incidentId = Guid.CreateVersion7();
        var envelope = CreateEnvelope(incidentId);

        await using (var transaction = await _dbContext.Database.BeginTransactionAsync(CancellationToken.None))
        {
            var writer = new OutboxWriter(_dbContext);
            writer.Enqueue(envelope, AggregateTypes.Incident, incidentId.ToString());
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

        context.Outbox.Add(CreateMessage(envelope, incidentId.ToString()));
        await context.SaveChangesAsync(CancellationToken.None);

        context.Outbox.Add(CreateMessage(envelope, incidentId.ToString()));

        await Assert.ThrowsAsync<DbUpdateException>(
            () => context.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public void Enqueue_SameEnvelopeTwice_ThrowsBeforeSaving()
    {
        var incidentId = Guid.CreateVersion7();
        var envelope = CreateEnvelope(incidentId);

        var writer = new OutboxWriter(_dbContext);
        writer.Enqueue(envelope, AggregateTypes.Incident, incidentId.ToString());

        var exception = Assert.Throws<InvalidOperationException>(
            () => writer.Enqueue(envelope, AggregateTypes.Incident, incidentId.ToString()));

        Assert.Contains(envelope.EventId.ToString(), exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Enqueue_EmptyPartitionKey_Throws()
    {
        var envelope = CreateEnvelope(Guid.CreateVersion7());
        var writer = new OutboxWriter(_dbContext);

        Assert.Throws<ArgumentException>(
            () => writer.Enqueue(envelope, AggregateTypes.Incident, " "));
    }

    [Fact]
    public async Task Enqueue_SetsCreatedAtToWriteTime_NotEventTime()
    {
        var incidentId = Guid.CreateVersion7();
        var occurredAt = DateTimeOffset.UtcNow.AddHours(-2);
        var envelope = CreateEnvelope(incidentId, occurredAt);

        var before = DateTimeOffset.UtcNow;

        var writer = new OutboxWriter(_dbContext);
        writer.Enqueue(envelope, AggregateTypes.Incident, incidentId.ToString());
        await _dbContext.SaveChangesAsync(CancellationToken.None);

        var stored = await _dbContext.Outbox.SingleAsync(
            message => message.EventId == envelope.EventId,
            CancellationToken.None);

        Assert.True(stored.CreatedAt >= before, "created_at должен быть моментом записи, а не временем события.");
    }

    private DispatchDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<DispatchDbContext>()
            .UseNpgsql(postgres.ConnectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options;

        return new DispatchDbContext(options);
    }

    private static EventEnvelope<IncidentCreatedV1> CreateEnvelope(Guid incidentId, DateTimeOffset? occurredAt = null)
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
            correlationId: Guid.CreateVersion7(),
            occurredAt: occurredAt);

    private static OutboxMessage CreateMessage(EventEnvelope<IncidentCreatedV1> envelope, string aggregateId)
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
