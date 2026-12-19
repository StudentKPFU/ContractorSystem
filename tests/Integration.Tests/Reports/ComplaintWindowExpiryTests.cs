using Contracts.Common;
using Contracts.Events;
using Contracts.Events.Incident;
using IncidentService.Domain.Incidents;
using IncidentService.Infrastructure.Incidents;
using IncidentService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integration.Tests.Reports;

/// <summary>Проверяет C-06: автозакрытие инцидентов по истечении окна.</summary>
[Collection(IncidentCollection.Name)]
public sealed class ComplaintWindowExpiryTests(PostgresFixture postgres) : IAsyncLifetime
{
    private IncidentApiFactory _factory = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _factory = new IncidentApiFactory(
            postgres.ConnectionString,
            kafkaBootstrapServers: "localhost:1",
            startBackgroundServices: false);
        await _factory.ResetDatabaseAsync();
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task ExpireDue_ClosesWindowAndQueuesAutoTimeout()
    {
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        var seed = await IncidentClosureSeed.AwaitingAsync(
            _factory,
            Guid.CreateVersion7(),
            now.AddDays(-8));

        var expired = await ExpireAsync(now);

        Assert.Equal(1, expired);
        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();
        var incident = await dbContext.Incidents.AsNoTracking().SingleAsync(item => item.Id == seed.IncidentId);
        var window = await dbContext.ComplaintWindows.AsNoTracking().SingleAsync(item => item.IncidentId == seed.IncidentId);

        Assert.Equal(ComplaintWindowStatus.Expired, window.Status);
        Assert.Equal(now, window.ClosedAt);
        Assert.Equal(IncidentStatus.Closed, incident.Status);
        Assert.Equal(IncidentCloseReason.AutoTimeout, incident.CloseReason);
        Assert.Equal(now, incident.ClosedAt);

        var message = Assert.Single(await dbContext.Outbox.AsNoTracking().ToListAsync());
        Assert.Equal(EventTypeNames.IncidentClosed, message.EventType);
        var envelope = EventSerializer.Deserialize<EventEnvelope<IncidentClosedV1>>(message.Payload);
        Assert.Equal(seed.IncidentId, envelope.Payload.IncidentId);
        Assert.Equal("AutoTimeout", envelope.Payload.CloseReason);
        Assert.Null(envelope.Payload.ClosedBy);
        Assert.Equal(now, envelope.Payload.ClosedAt);
        Assert.Null(envelope.ActorId);
        Assert.Null(envelope.ActorRole);
    }

    [Fact]
    public async Task ExpireDue_LeavesOpenUnexpiredWindowUntouched()
    {
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        _ = await IncidentClosureSeed.AwaitingAsync(
            _factory,
            Guid.CreateVersion7(),
            now.AddDays(-1));

        Assert.Equal(0, await ExpireAsync(now));

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();
        Assert.Equal(ComplaintWindowStatus.Open, (await dbContext.ComplaintWindows.SingleAsync()).Status);
        Assert.Equal(IncidentStatus.AwaitingResident, (await dbContext.Incidents.SingleAsync()).Status);
        Assert.Empty(await dbContext.Outbox.ToListAsync());
    }

    [Fact]
    public async Task ExpireDue_DoesNotTouchAlreadyDecidedWindow()
    {
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        var seed = await IncidentClosureSeed.AwaitingAsync(
            _factory,
            Guid.CreateVersion7(),
            now.AddDays(-8));

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();
            var window = await dbContext.ComplaintWindows.SingleAsync(item => item.IncidentId == seed.IncidentId);
            var incident = await dbContext.Incidents.SingleAsync(item => item.Id == seed.IncidentId);
            var decidedAt = now.AddDays(-2);
            window.Confirm(decidedAt);
            incident.ConfirmByResident(decidedAt);
            await dbContext.SaveChangesAsync();
        }

        Assert.Equal(0, await ExpireAsync(now));
    }

    [Fact]
    public async Task ExpireDue_Repeated_DoesNotCreateDuplicateEvent()
    {
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        await IncidentClosureSeed.AwaitingAsync(_factory, Guid.CreateVersion7(), now.AddDays(-8));

        Assert.Equal(1, await ExpireAsync(now));
        Assert.Equal(0, await ExpireAsync(now.AddMinutes(1)));

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();
        Assert.Single(await dbContext.Outbox.ToListAsync());
    }

    [Fact]
    public async Task ExpireDue_TwoReplicasAtOnce_CreateSingleEvent()
    {
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        await IncidentClosureSeed.AwaitingAsync(_factory, Guid.CreateVersion7(), now.AddDays(-8));

        var processed = await Task.WhenAll(
            Task.Run(() => ExpireAsync(now)),
            Task.Run(() => ExpireAsync(now)));

        Assert.Equal(1, processed.Sum());
        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();
        Assert.Single(await dbContext.Outbox.ToListAsync());
    }

    private async Task<int> ExpireAsync(DateTimeOffset now)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var processor = scope.ServiceProvider.GetRequiredService<ComplaintWindowExpiryProcessor>();
        return await processor.ExpireDueAsync(now);
    }
}
