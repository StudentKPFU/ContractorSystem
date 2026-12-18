using Contracts.Events;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Outbox;
using DispatchService.Domain.WorkOrders;
using DispatchService.Infrastructure.Persistence;
using DispatchService.Infrastructure.Sla;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integration.Tests.Dispatch;

/// <summary>
/// Проверяет SLA-сканер: снапшот нарушения, Outbox, курсор и защиту от повторов.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class SlaViolationScannerTests(SlaViolationScannerFixture fixture)
    : IClassFixture<SlaViolationScannerFixture>
{
    private static readonly DateTimeOffset StartedAt = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

    private readonly Guid _contractorId = Guid.CreateVersion7();
    private DispatchApiFactory Factory => fixture.Factory;

    [Fact]
    public async Task Scan_ReactionDeadlinePassed_StoresSnapshotAndQueuesEvent()
    {
        await fixture.ResetAsync();
        var workOrderId = await SeedAsync(_ => { });
        var detectedAt = StartedAt.AddMinutes(12).AddSeconds(30);

        var detected = await ScanAsync(detectedAt);

        Assert.Equal(1, detected);

        var violation = Assert.Single(await LoadViolationsAsync(workOrderId));
        Assert.NotEqual(Guid.Empty, violation.Id);
        Assert.Equal(workOrderId, violation.WorkOrderId);
        Assert.Equal(_contractorId, violation.ContractorId);
        Assert.Equal(SlaBreachType.Reaction, violation.BreachType);
        Assert.Equal(StartedAt.AddMinutes(10), violation.DeadlineAt);
        Assert.Equal(detectedAt, violation.DetectedAt);
        Assert.Equal(2, violation.OverdueMinutes);

        var message = Assert.Single(await LoadOutboxAsync(workOrderId));
        Assert.Equal(AggregateTypes.WorkOrder, message.AggregateType);
        Assert.Equal(workOrderId.ToString(), message.AggregateId);
        Assert.Equal(EventTypeNames.SlaViolationDetected, message.EventType);

        var envelope = EventSerializer.Deserialize<EventEnvelope<SlaViolationDetectedV1>>(message.Payload);
        Assert.Equal(violation.Id, envelope.Payload.ViolationId);
        Assert.Equal(workOrderId, envelope.Payload.WorkOrderId);
        Assert.Equal(violation.SlaIntervalId, envelope.Payload.SlaIntervalId);
        Assert.Equal(_contractorId, envelope.Payload.ContractorId);
        Assert.Equal("Reaction", envelope.Payload.BreachType);
        Assert.Equal(violation.DeadlineAt, envelope.Payload.DeadlineAt);
        Assert.Equal(detectedAt, envelope.Payload.DetectedAt);
        Assert.Equal(2, envelope.Payload.OverdueMinutes);
        Assert.Equal(detectedAt, envelope.OccurredAt);
        Assert.Equal(_contractorId, envelope.TenantId);
        Assert.Null(envelope.ActorId);
        Assert.Null(envelope.ActorRole);
        Assert.Null(envelope.CausationId);

        var cursor = Assert.Single(await LoadCursorsAsync());
        Assert.Equal(detectedAt, cursor.LastScannedDeadline);
    }

    [Fact]
    public async Task Scan_ReactionOnTimeAndResolutionMissed_QueuesResolution()
    {
        await fixture.ResetAsync();
        var workOrderId = await SeedAsync(order => order.Accept(Guid.CreateVersion7(), StartedAt.AddMinutes(5)));
        await ScanAsync(StartedAt.AddMinutes(30));

        var detected = await ScanAsync(StartedAt.AddMinutes(61));

        Assert.Equal(1, detected);
        var violation = Assert.Single(await LoadViolationsAsync(workOrderId));
        Assert.Equal(SlaBreachType.Resolution, violation.BreachType);
        Assert.Equal(StartedAt.AddMinutes(60), violation.DeadlineAt);
        Assert.Equal(StartedAt.AddMinutes(61), violation.DetectedAt);
        Assert.Equal(1, violation.OverdueMinutes);

        var envelope = await LoadSingleEventAsync(workOrderId);
        Assert.Equal("Resolution", envelope.Payload.BreachType);
    }

    [Fact]
    public async Task Scan_ReactionRejectedBeforeDeadline_DoesNotCreateViolation()
    {
        await fixture.ResetAsync();
        var workOrderId = await SeedAsync(order =>
            order.RejectByContractor(Guid.CreateVersion7(), "Не наш профиль", StartedAt.AddMinutes(5)));

        var detected = await ScanAsync(StartedAt.AddMinutes(12));

        Assert.Equal(0, detected);
        Assert.Empty(await LoadViolationsAsync(workOrderId));
        Assert.Empty(await LoadOutboxAsync(workOrderId));
        Assert.Equal(StartedAt.AddMinutes(12), Assert.Single(await LoadCursorsAsync()).LastScannedDeadline);
    }

    [Fact]
    public async Task Scan_StoppedAfterDeadlineBeforeScan_StillCreatesViolation()
    {
        await fixture.ResetAsync();
        var workOrderId = await SeedAsync(order =>
        {
            order.Accept(Guid.CreateVersion7(), StartedAt.AddMinutes(5));
            order.Close(WorkOrderCloseReason.Resolved, StartedAt.AddMinutes(65));
        });

        var detected = await ScanAsync(StartedAt.AddMinutes(70));

        Assert.Equal(1, detected);
        var violation = Assert.Single(await LoadViolationsAsync(workOrderId));
        Assert.Equal(SlaBreachType.Resolution, violation.BreachType);
    }

    [Fact]
    public async Task Scan_ReactionAcceptedLate_QueuesOnlyReactionEvenAfterResolutionDeadline()
    {
        await fixture.ResetAsync();
        var workOrderId = await SeedAsync(order =>
            order.Accept(Guid.CreateVersion7(), StartedAt.AddMinutes(12)));

        Assert.Equal(1, await ScanAsync(StartedAt.AddMinutes(70)));
        Assert.Equal(0, await ScanAsync(StartedAt.AddMinutes(80)));

        var violation = Assert.Single(await LoadViolationsAsync(workOrderId));
        Assert.Equal(SlaBreachType.Reaction, violation.BreachType);
        var envelope = await LoadSingleEventAsync(workOrderId);
        Assert.Equal("Reaction", envelope.Payload.BreachType);
    }

    [Fact]
    public async Task Scan_Repeated_DoesNotCreateDuplicate()
    {
        await fixture.ResetAsync();
        var workOrderId = await SeedAsync(_ => { });
        var detectedAt = StartedAt.AddMinutes(12);

        Assert.Equal(1, await ScanAsync(detectedAt));
        Assert.Equal(0, await ScanAsync(detectedAt.AddMinutes(1)));
        Assert.Equal(0, await ScanAsync(detectedAt.AddMinutes(2)));

        Assert.Single(await LoadViolationsAsync(workOrderId));
        Assert.Single(await LoadOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task Scan_AfterDowntime_CatchesUpMissedDeadlines()
    {
        await fixture.ResetAsync();
        var workOrderId = await SeedAsync(_ => { });

        Assert.Equal(0, await ScanAsync(StartedAt.AddMinutes(1)));
        Assert.Equal(1, await ScanAsync(StartedAt.AddMinutes(62)));

        var violation = Assert.Single(await LoadViolationsAsync(workOrderId));
        Assert.Equal(SlaBreachType.Reaction, violation.BreachType);
        Assert.Equal(StartedAt.AddMinutes(62), violation.DetectedAt);
    }

    [Fact]
    public async Task Scan_TwoReplicasAtOnce_CreateSingleViolationAndOutboxMessage()
    {
        await fixture.ResetAsync();
        var workOrderId = await SeedAsync(_ => { });
        var detectedAt = StartedAt.AddMinutes(12);

        var results = await Task.WhenAll(
            Task.Run(() => ScanAsync(detectedAt)),
            Task.Run(() => ScanAsync(detectedAt)));

        Assert.Equal(1, results.Sum());
        Assert.Single(await LoadViolationsAsync(workOrderId));
        Assert.Single(await LoadOutboxAsync(workOrderId));
    }

    private async Task<Guid> SeedAsync(Action<WorkOrder> configure)
    {
        using var scope = Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var workOrder = WorkOrder.Assign(
            primaryIncidentId: Guid.CreateVersion7(),
            categoryCode: "WATER",
            cityCode: "PERM",
            assetId: null,
            latitude: 55.75,
            longitude: 37.61,
            contractorId: _contractorId,
            projectionVersion: 1,
            slaPlan: new SlaPlan(
                SlaRuleId: Guid.CreateVersion7(),
                Priority: "Normal",
                ReactionMinutes: 10,
                ResolutionMinutes: 60),
            triggerEventId: Guid.CreateVersion7(),
            now: StartedAt);

        configure(workOrder);
        dbContext.WorkOrders.Add(workOrder);
        await dbContext.SaveChangesAsync();
        return workOrder.Id;
    }

    private async Task<int> ScanAsync(DateTimeOffset now)
    {
        using var scope = Factory.Services.CreateScope();
        var scanner = scope.ServiceProvider.GetRequiredService<SlaViolationScanner>();
        return await scanner.ScanOnceAsync(now);
    }

    private async Task<IReadOnlyList<SlaViolation>> LoadViolationsAsync(Guid workOrderId)
    {
        using var scope = Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        return await dbContext.SlaViolations
            .AsNoTracking()
            .Where(violation => violation.WorkOrderId == workOrderId)
            .OrderBy(violation => violation.DetectedAt)
            .ToListAsync();
    }

    private async Task<IReadOnlyList<OutboxMessage>> LoadOutboxAsync(Guid workOrderId)
    {
        using var scope = Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var aggregateId = workOrderId.ToString();
        return await dbContext.Outbox
            .AsNoTracking()
            .Where(message => message.AggregateId == aggregateId)
            .OrderBy(message => message.Id)
            .ToListAsync();
    }

    private async Task<IReadOnlyList<SlaScanCursor>> LoadCursorsAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        return await dbContext.SlaScanCursors.AsNoTracking().ToListAsync();
    }

    private async Task<EventEnvelope<SlaViolationDetectedV1>> LoadSingleEventAsync(Guid workOrderId)
    {
        var message = Assert.Single(await LoadOutboxAsync(workOrderId));
        return EventSerializer.Deserialize<EventEnvelope<SlaViolationDetectedV1>>(message.Payload);
    }
}
