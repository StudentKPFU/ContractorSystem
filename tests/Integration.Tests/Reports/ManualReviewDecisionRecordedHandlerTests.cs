using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Outbox;
using IncidentService.Domain.Incidents;
using IncidentService.Infrastructure.Persistence;
using IncidentService.Infrastructure.WorkOrders;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Integration.Tests.Reports;

/// <summary>Проверяет закрытие инцидентов по решению мэрии.</summary>
[Collection(IncidentCollection.Name)]
public sealed class ManualReviewDecisionRecordedHandlerTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly DateTimeOffset DecidedAt = new(2026, 12, 19, 15, 0, 0, TimeSpan.Zero);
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
    public async Task ConfirmCompletion_ClosesAllIncidentsAsAdminDecision()
    {
        var first = await IncidentClosureSeed.RegisteredAsync(
            _factory,
            Guid.CreateVersion7(),
            DecidedAt.AddHours(-3));
        var second = await IncidentClosureSeed.RegisteredAsync(
            _factory,
            Guid.CreateVersion7(),
            DecidedAt.AddHours(-3));
        var envelope = CreateEnvelope(
            "ConfirmCompletion",
            [first.IncidentId, second.IncidentId]);

        await HandleAsync(envelope);
        await HandleAsync(envelope);

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();
        var incidents = await dbContext.Incidents.AsNoTracking().ToListAsync();
        Assert.Equal(2, incidents.Count);
        Assert.All(incidents, incident =>
        {
            Assert.Equal(IncidentStatus.Closed, incident.Status);
            Assert.Equal(IncidentCloseReason.AdminDecision, incident.CloseReason);
            Assert.Equal(envelope.Payload.DecisionReason, incident.CloseComment);
            Assert.Equal(DecidedAt, incident.ClosedAt);
        });

        await using var checkScope = _factory.Services.CreateAsyncScope();
        var checkContext = checkScope.ServiceProvider.GetRequiredService<IncidentDbContext>();
        var outbox = await checkContext.Outbox.AsNoTracking().ToListAsync();
        Assert.Equal(2, outbox.Count);
        Assert.All(outbox, message =>
        {
            Assert.Equal(EventTypeNames.IncidentClosed, message.EventType);
            var closed = EventSerializer.Deserialize<EventEnvelope<IncidentClosedV1>>(message.Payload);
            Assert.Equal("AdminDecision", closed.Payload.CloseReason);
            Assert.Equal(envelope.Payload.DecidedBy, closed.Payload.ClosedBy);
            Assert.Equal(DecidedAt, closed.Payload.ClosedAt);
        });
    }

    [Fact]
    public async Task Rework_DoesNotCloseIncidents()
    {
        var seed = await IncidentClosureSeed.RegisteredAsync(
            _factory,
            Guid.CreateVersion7(),
            DecidedAt.AddHours(-3));

        await HandleAsync(CreateEnvelope("Rework", [seed.IncidentId]));

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();
        var incident = await dbContext.Incidents.AsNoTracking().SingleAsync();
        Assert.Equal(IncidentStatus.Registered, incident.Status);
        Assert.Null(incident.CloseReason);
    }

    private async Task HandleAsync(EventEnvelope<ManualReviewDecisionRecordedV1> envelope)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();
        var handler = new ManualReviewDecisionRecordedHandler(
            dbContext,
            new OutboxWriter(dbContext),
            NullLogger<ManualReviewDecisionRecordedHandler>.Instance);
        await handler.HandleAsync(envelope, CancellationToken.None);
        await dbContext.SaveChangesAsync();
    }

    private static EventEnvelope<ManualReviewDecisionRecordedV1> CreateEnvelope(
        string decision,
        IReadOnlyList<Guid> incidentIds)
        => EventEnvelope<ManualReviewDecisionRecordedV1>.Create(
            new ManualReviewDecisionRecordedV1
            {
                ManualReviewId = Guid.CreateVersion7(),
                WorkOrderId = Guid.CreateVersion7(),
                IncidentIds = incidentIds,
                Kind = "ResidentDispute",
                Decision = decision,
                DecisionReason = "Решение мэрии",
                DecidedBy = Guid.CreateVersion7(),
                DecidedAt = DecidedAt,
            },
            Guid.CreateVersion7());
}
