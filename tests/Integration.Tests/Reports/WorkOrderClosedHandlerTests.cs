using Contracts.Events;
using Contracts.Events.WorkOrder;
using IncidentService.Domain.Incidents;
using IncidentService.Infrastructure.Persistence;
using IncidentService.Infrastructure.WorkOrders;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Integration.Tests.Reports;

/// <summary>Проверяет C-02: открытие окна по WorkOrderClosed(Resolved).</summary>
[Collection(IncidentCollection.Name)]
public sealed class WorkOrderClosedHandlerTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly DateTimeOffset ClosedAt = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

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
    public async Task Resolved_OpensWindowForEachLinkedIncident()
    {
        var first = await IncidentClosureSeed.RegisteredAsync(
            _factory, Guid.CreateVersion7(), ClosedAt.AddHours(-3));
        var second = await IncidentClosureSeed.RegisteredAsync(
            _factory, Guid.CreateVersion7(), ClosedAt.AddHours(-3));
        var workOrderId = Guid.CreateVersion7();

        await HandleAsync(CreateEnvelope(workOrderId, first.IncidentId, [first.IncidentId, second.IncidentId]));

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();
        var windows = await dbContext.ComplaintWindows.AsNoTracking().ToListAsync();

        Assert.Equal(2, windows.Count);
        Assert.All(windows, window =>
        {
            Assert.Equal(workOrderId, window.SourceWorkOrderId);
            Assert.Equal(ClosedAt, window.OpenedAt);
            Assert.Equal(ClosedAt.AddDays(7), window.ExpiresAt);
            Assert.Equal(ComplaintWindowStatus.Open, window.Status);
            Assert.Null(window.ClosedAt);
        });

        var incidents = await dbContext.Incidents.AsNoTracking().ToListAsync();
        Assert.All(incidents, incident =>
        {
            Assert.Equal(IncidentStatus.AwaitingResident, incident.Status);
            Assert.Equal(ClosedAt, incident.ResolvedAt);
            Assert.Null(incident.CloseReason);
        });
    }

    [Theory]
    [InlineData("Cancelled")]
    [InlineData("Reassigned")]
    public async Task NotResolved_DoesNotOpenWindow(string closeReason)
    {
        var seed = await IncidentClosureSeed.RegisteredAsync(
            _factory, Guid.CreateVersion7(), ClosedAt.AddHours(-3));

        await HandleAsync(CreateEnvelope(
            Guid.CreateVersion7(),
            seed.IncidentId,
            [seed.IncidentId],
            closeReason));

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();

        Assert.Empty(await dbContext.ComplaintWindows.ToListAsync());
        Assert.Equal(IncidentStatus.Registered, (await dbContext.Incidents.SingleAsync()).Status);
    }

    [Fact]
    public async Task RepeatedEvent_DoesNotCreateSecondWindow()
    {
        var seed = await IncidentClosureSeed.RegisteredAsync(
            _factory, Guid.CreateVersion7(), ClosedAt.AddHours(-3));
        var envelope = CreateEnvelope(
            Guid.CreateVersion7(),
            seed.IncidentId,
            [seed.IncidentId, seed.IncidentId]);

        await HandleAsync(envelope);
        await HandleAsync(envelope);

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();

        Assert.Single(await dbContext.ComplaintWindows.ToListAsync());
        Assert.Equal(IncidentStatus.AwaitingResident, (await dbContext.Incidents.SingleAsync()).Status);
    }

    [Fact]
    public async Task UnknownIncident_RollsBackWholeHandler()
    {
        var seed = await IncidentClosureSeed.RegisteredAsync(
            _factory, Guid.CreateVersion7(), ClosedAt.AddHours(-3));
        var unknownId = Guid.CreateVersion7();

        await Assert.ThrowsAsync<InvalidOperationException>(() => HandleAsync(CreateEnvelope(
            Guid.CreateVersion7(),
            seed.IncidentId,
            [seed.IncidentId, unknownId])));

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();

        Assert.Empty(await dbContext.ComplaintWindows.ToListAsync());
        Assert.Equal(IncidentStatus.Registered, (await dbContext.Incidents.SingleAsync()).Status);
    }

    private async Task HandleAsync(EventEnvelope<WorkOrderClosedV1> envelope)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();
        var handler = new WorkOrderClosedHandler(dbContext, NullLogger<WorkOrderClosedHandler>.Instance);

        await handler.HandleAsync(envelope, CancellationToken.None);
        await dbContext.SaveChangesAsync();
    }

    private static EventEnvelope<WorkOrderClosedV1> CreateEnvelope(
        Guid workOrderId,
        Guid primaryIncidentId,
        IReadOnlyList<Guid> incidentIds,
        string closeReason = "Resolved")
    {
        var payload = new WorkOrderClosedV1
        {
            WorkOrderId = workOrderId,
            IncidentId = primaryIncidentId,
            IncidentIds = incidentIds,
            ClosedAt = ClosedAt,
            CloseReason = closeReason,
            AttachmentIds = [Guid.CreateVersion7()],
            CompletionId = Guid.CreateVersion7(),
        };

        return EventEnvelope<WorkOrderClosedV1>.Create(
            payload,
            Guid.CreateVersion7(),
            ClosedAt);
    }
}
