using Contracts.Events;
using Contracts.Events.Incident;
using DispatchService.Application.Incidents;
using DispatchService.Application.Routing;
using DispatchService.Application.Sla;
using DispatchService.Application.WorkOrders;
using DispatchService.Domain.WorkOrders;
using DispatchService.Infrastructure.Incidents;
using DispatchService.Infrastructure.Persistence;
using DispatchService.Infrastructure.Projections;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Integration.Tests.WorkOrders;

/// <summary>
/// Проверяет N-13: поиск дубликата по ADR-015 и привязку инцидента к существующему наряду.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class WorkOrderDuplicateTests(WorkOrderDuplicateFixture fixture)
    : IClassFixture<WorkOrderDuplicateFixture>
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
    private readonly Guid _contractorId = Guid.CreateVersion7();
    private readonly Guid _otherContractorId = Guid.CreateVersion7();

    [Fact]
    public async Task Incident_WithoutCandidate_CreatesWorkOrderAsBefore()
    {
        await fixture.ResetAsync();
        const string category = "NO_DUPLICATE";
        await SeedCategoryAsync(category);
        var routing = new StubRoutingService(_otherContractorId);
        var sla = new StubSlaRuleResolver();
        var envelope = CreateEnvelope(category, BaseTime);

        await HandleAsync(envelope, routing, sla);

        await using var dbContext = fixture.CreateContext();
        var workOrder = Assert.Single(await dbContext.WorkOrders.AsNoTracking().ToListAsync());
        Assert.Equal(envelope.Payload.IncidentId, workOrder.PrimaryIncidentId);
        Assert.Equal(WorkOrderStatus.Assigned, workOrder.Status);
        Assert.Equal(1, routing.Calls);
        Assert.Equal(1, sla.Calls);
        Assert.Equal(EventTypeNames.WorkOrderAssigned, Assert.Single(await dbContext.Outbox.ToListAsync()).EventType);
    }

    [Fact]
    public async Task Incident_WithinRadius_LinksDuplicateWithoutNewWorkOrder()
    {
        await fixture.ResetAsync();
        const string category = "WATER";
        await SeedCategoryAsync(category, radiusMeters: 50);
        var existing = await SeedWorkOrderAsync(
            category,
            BaseTime,
            BaseTime,
            contractorId: _contractorId,
            assetId: null);
        var routing = new StubRoutingService(_otherContractorId);
        var sla = new StubSlaRuleResolver();
        var envelope = CreateEnvelope(
            category,
            BaseTime.AddMinutes(5),
            latitude: 55.7501,
            longitude: 37.61);
        Assert.NotEqual(existing.ContractorId, routing.ContractorId);

        await HandleAsync(envelope, routing, sla);

        await using var dbContext = fixture.CreateContext();
        Assert.Equal(existing.Id, Assert.Single(await dbContext.WorkOrders.AsNoTracking().ToListAsync()).Id);
        Assert.Equal(0, routing.Calls);
        Assert.Equal(0, sla.Calls);
        Assert.Empty(await dbContext.Outbox.ToListAsync());

        var duplicate = await dbContext.WorkOrderIncidents
            .AsNoTracking()
            .SingleAsync(link => link.IncidentId == envelope.Payload.IncidentId);
        Assert.Equal(existing.Id, duplicate.WorkOrderId);
        Assert.Equal(WorkOrderIncidentLinkType.Duplicate, duplicate.LinkType);
        Assert.Equal(WorkOrderIncidentLinkedBy.System, duplicate.LinkedBy);
        Assert.Contains("расстоянию", duplicate.LinkReason, StringComparison.Ordinal);
        Assert.Equal(envelope.Payload.RegisteredAt, duplicate.IncidentRegisteredAt);
        Assert.Equal(envelope.Payload.Latitude, duplicate.IncidentLatitude);
        Assert.Equal(envelope.Payload.Longitude, duplicate.IncidentLongitude);
        Assert.Null(duplicate.IncidentAssetId);
    }

    [Fact]
    public async Task Incident_WithSameAssetOutsideRadius_LinksDuplicate()
    {
        await fixture.ResetAsync();
        const string category = "WATER";
        await SeedCategoryAsync(category, radiusMeters: 50);
        var assetId = Guid.CreateVersion7();
        var existing = await SeedWorkOrderAsync(
            category,
            BaseTime,
            BaseTime,
            assetId: assetId);
        var routing = new StubRoutingService(_otherContractorId);
        var envelope = CreateEnvelope(
            category,
            BaseTime.AddMinutes(5),
            assetId: assetId,
            latitude: 56.75);

        await HandleAsync(envelope, routing, new StubSlaRuleResolver());

        await using var dbContext = fixture.CreateContext();
        Assert.Single(await dbContext.WorkOrders.AsNoTracking().ToListAsync());
        var duplicate = await dbContext.WorkOrderIncidents
            .AsNoTracking()
            .SingleAsync(link => link.IncidentId == envelope.Payload.IncidentId);
        Assert.Equal(existing.Id, duplicate.WorkOrderId);
        Assert.Equal(assetId, duplicate.IncidentAssetId);
        Assert.Equal("Совпадение по assetId", duplicate.LinkReason);
        Assert.Equal(0, routing.Calls);
    }

    [Fact]
    public async Task Incident_DifferentCategory_DoesNotUseAnotherWorkOrder()
    {
        await fixture.ResetAsync();
        await SeedCategoryAsync("WATER");
        await SeedWorkOrderAsync("ROAD", BaseTime, BaseTime);
        var routing = new StubRoutingService(_otherContractorId);
        var envelope = CreateEnvelope("WATER", BaseTime.AddMinutes(5));

        await HandleAsync(envelope, routing, new StubSlaRuleResolver());

        await using var dbContext = fixture.CreateContext();
        Assert.Equal(2, await dbContext.WorkOrders.CountAsync());
        Assert.Equal(1, routing.Calls);
    }

    [Fact]
    public async Task Incident_DifferentAssetInsideRadius_LinksByDistance()
    {
        await fixture.ResetAsync();
        const string category = "WATER";
        await SeedCategoryAsync(category);
        var existing = await SeedWorkOrderAsync(
            category,
            BaseTime,
            BaseTime,
            assetId: Guid.CreateVersion7());
        var envelope = CreateEnvelope(
            category,
            BaseTime.AddMinutes(5),
            assetId: Guid.CreateVersion7());

        await HandleAsync(envelope, new StubRoutingService(_otherContractorId), new StubSlaRuleResolver());

        await using var dbContext = fixture.CreateContext();
        var duplicate = await dbContext.WorkOrderIncidents
            .AsNoTracking()
            .SingleAsync(link => link.IncidentId == envelope.Payload.IncidentId);
        Assert.Equal(existing.Id, duplicate.WorkOrderId);
        Assert.Contains("расстоянию", duplicate.LinkReason, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(-25)]
    [InlineData(25)]
    public async Task Incident_OutsideWindow_DoesNotLink(int hoursFromPrimary)
    {
        await fixture.ResetAsync();
        const string category = "WATER";
        await SeedCategoryAsync(category, windowHours: 24);
        await SeedWorkOrderAsync(category, BaseTime, BaseTime);
        var envelope = CreateEnvelope(category, BaseTime.AddHours(hoursFromPrimary));

        await HandleAsync(envelope, new StubRoutingService(_otherContractorId), new StubSlaRuleResolver());

        await using var dbContext = fixture.CreateContext();
        Assert.Equal(2, await dbContext.WorkOrders.CountAsync());
        Assert.DoesNotContain(
            await dbContext.WorkOrderIncidents.AsNoTracking().ToListAsync(),
            link => link.IncidentId == envelope.Payload.IncidentId && link.LinkType == WorkOrderIncidentLinkType.Duplicate);
    }

    [Theory]
    [InlineData(-24)]
    [InlineData(24)]
    public async Task Incident_AtExactWindowBoundary_LinksDuplicate(int hoursFromPrimary)
    {
        await fixture.ResetAsync();
        const string category = "WATER";
        await SeedCategoryAsync(category, windowHours: 24);
        await SeedWorkOrderAsync(category, BaseTime, BaseTime);
        var envelope = CreateEnvelope(category, BaseTime.AddHours(hoursFromPrimary));

        await HandleAsync(envelope, new StubRoutingService(_otherContractorId), new StubSlaRuleResolver());

        await using var dbContext = fixture.CreateContext();
        Assert.Single(await dbContext.WorkOrders.AsNoTracking().ToListAsync());
        Assert.Contains(
            await dbContext.WorkOrderIncidents.AsNoTracking().ToListAsync(),
            link => link.IncidentId == envelope.Payload.IncidentId && link.LinkType == WorkOrderIncidentLinkType.Duplicate);
    }

    [Fact]
    public async Task Incident_ClosedWorkOrderIsNotCandidate()
    {
        await fixture.ResetAsync();
        const string category = "WATER";
        await SeedCategoryAsync(category);
        var closed = await SeedWorkOrderAsync(
            category,
            BaseTime,
            BaseTime,
            status: WorkOrderStatus.Closed);
        var routing = new StubRoutingService(_otherContractorId);
        var envelope = CreateEnvelope(category, BaseTime.AddMinutes(5));

        await HandleAsync(envelope, routing, new StubSlaRuleResolver());

        await using var dbContext = fixture.CreateContext();
        Assert.Equal(WorkOrderStatus.Closed, (await dbContext.WorkOrders.AsNoTracking().SingleAsync(w => w.Id == closed.Id)).Status);
        Assert.Equal(2, await dbContext.WorkOrders.CountAsync());
        Assert.Equal(1, routing.Calls);
    }

    [Fact]
    public async Task Incident_ManualReviewWorkOrderRemainsCandidate()
    {
        await fixture.ResetAsync();
        const string category = "WATER";
        await SeedCategoryAsync(category);
        var review = await SeedWorkOrderAsync(
            category,
            BaseTime,
            BaseTime,
            status: WorkOrderStatus.ManualReview);
        var envelope = CreateEnvelope(category, BaseTime.AddMinutes(5));

        await HandleAsync(envelope, new StubRoutingService(_otherContractorId), new StubSlaRuleResolver());

        await using var dbContext = fixture.CreateContext();
        Assert.Single(await dbContext.WorkOrders.AsNoTracking().ToListAsync());
        var duplicate = await dbContext.WorkOrderIncidents
            .AsNoTracking()
            .SingleAsync(link => link.IncidentId == envelope.Payload.IncidentId);
        Assert.Equal(review.Id, duplicate.WorkOrderId);
    }

    [Fact]
    public async Task Incident_WithMultipleCandidates_LinksEarliestWorkOrder()
    {
        await fixture.ResetAsync();
        const string category = "WATER";
        await SeedCategoryAsync(category);
        await SeedWorkOrderAsync(category, BaseTime.AddHours(-2), BaseTime.AddHours(-2));
        var earliest = await SeedWorkOrderAsync(category, BaseTime.AddHours(-3), BaseTime.AddHours(-3));
        await SeedWorkOrderAsync(category, BaseTime.AddHours(-1), BaseTime.AddHours(-1));
        var envelope = CreateEnvelope(category, BaseTime);

        await HandleAsync(envelope, new StubRoutingService(_otherContractorId), new StubSlaRuleResolver());

        await using var dbContext = fixture.CreateContext();
        var duplicate = await dbContext.WorkOrderIncidents
            .AsNoTracking()
            .SingleAsync(link => link.IncidentId == envelope.Payload.IncidentId);
        Assert.Equal(earliest.Id, duplicate.WorkOrderId);
    }

    [Fact]
    public async Task Incident_WithSameCreatedAt_LinksSmallestWorkOrderId()
    {
        await fixture.ResetAsync();
        const string category = "WATER";
        await SeedCategoryAsync(category);
        var first = await SeedWorkOrderAsync(category, BaseTime.AddHours(-1), BaseTime.AddHours(-1));
        var second = await SeedWorkOrderAsync(category, BaseTime.AddHours(-1), BaseTime.AddHours(-1));
        var expected = new[] { first.Id, second.Id }.OrderBy(id => id).First();
        var envelope = CreateEnvelope(category, BaseTime);

        await HandleAsync(envelope, new StubRoutingService(_otherContractorId), new StubSlaRuleResolver());

        await using var dbContext = fixture.CreateContext();
        var duplicate = await dbContext.WorkOrderIncidents
            .AsNoTracking()
            .SingleAsync(link => link.IncidentId == envelope.Payload.IncidentId);
        Assert.Equal(expected, duplicate.WorkOrderId);
    }

    [Fact]
    public async Task Incident_WithoutCategoryProjection_FallsBackToNewWorkOrder()
    {
        await fixture.ResetAsync();
        await SeedWorkOrderAsync("UNKNOWN", BaseTime, BaseTime);
        var routing = new StubRoutingService(_otherContractorId);
        var envelope = CreateEnvelope("UNKNOWN", BaseTime.AddMinutes(5));

        await HandleAsync(envelope, routing, new StubSlaRuleResolver());

        await using var dbContext = fixture.CreateContext();
        Assert.Equal(2, await dbContext.WorkOrders.CountAsync());
        Assert.Equal(1, routing.Calls);
    }

    [Fact]
    public async Task CategoryLock_HoldsUntilTransactionCompletes()
    {
        await fixture.ResetAsync();
        await using var firstContext = fixture.CreateContext();
        await using var firstTransaction = await firstContext.Database.BeginTransactionAsync();
        var firstLock = new PostgresWorkOrderCategoryLock(firstContext);
        await firstLock.AcquireAsync("WATER");

        await using var secondContext = fixture.CreateContext();
        await using var secondTransaction = await secondContext.Database.BeginTransactionAsync();
        var secondLock = new PostgresWorkOrderCategoryLock(secondContext);
        var secondAcquire = secondLock.AcquireAsync("WATER");

        await Task.Delay(TimeSpan.FromMilliseconds(300));
        Assert.False(secondAcquire.IsCompleted);

        await firstTransaction.CommitAsync();
        await secondAcquire.WaitAsync(TimeSpan.FromSeconds(5));
        await secondTransaction.RollbackAsync();
    }

    [Fact]
    public async Task ConcurrentDistinctIncidents_CreateSingleWorkOrderAndOneDuplicateLink()
    {
        await fixture.ResetAsync();
        const string category = "WATER";
        await SeedCategoryAsync(category);
        var first = CreateEnvelope(category, BaseTime);
        var second = CreateEnvelope(category, BaseTime.AddMinutes(1));
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task HandleAtGateAsync(EventEnvelope<IncidentCreatedV1> envelope)
        {
            await gate.Task;
            await HandleAsync(
                envelope,
                new StubRoutingService(_otherContractorId),
                new StubSlaRuleResolver());
        }

        var firstTask = HandleAtGateAsync(first);
        var secondTask = HandleAtGateAsync(second);
        gate.SetResult();
        await Task.WhenAll(firstTask, secondTask);

        await using var dbContext = fixture.CreateContext();
        Assert.Single(await dbContext.WorkOrders.AsNoTracking().ToListAsync());
        var links = await dbContext.WorkOrderIncidents.AsNoTracking().ToListAsync();
        Assert.Equal(2, links.Count);
        Assert.Single(links, link => link.LinkType == WorkOrderIncidentLinkType.Primary);
        Assert.Single(links, link => link.LinkType == WorkOrderIncidentLinkType.Duplicate);
        Assert.Single(await dbContext.Outbox.AsNoTracking().ToListAsync());
    }

    private async Task HandleAsync(
        EventEnvelope<IncidentCreatedV1> envelope,
        StubRoutingService routing,
        StubSlaRuleResolver sla)
    {
        await using var dbContext = fixture.CreateContext();
        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var handler = new IncidentCreatedHandler(
            dbContext,
            new Contracts.Messaging.Outbox.OutboxWriter(dbContext),
            routing,
            sla,
            new WorkOrderDuplicateResolver(
                dbContext,
                NullLogger<WorkOrderDuplicateResolver>.Instance),
            new PostgresWorkOrderCategoryLock(dbContext),
            NullLogger<IncidentCreatedHandler>.Instance);

        await handler.HandleAsync(envelope, CancellationToken.None);
        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private async Task SeedCategoryAsync(
        string code,
        int windowHours = 24,
        int radiusMeters = 50)
    {
        await using var dbContext = fixture.CreateContext();
        dbContext.CategoryProjections.Add(new CategoryProjection
        {
            Code = code,
            Name = code,
            DefaultPriority = "Normal",
            DuplicateWindowHours = windowHours,
            DuplicateRadiusMeters = radiusMeters,
            IsActive = true,
        });
        await dbContext.SaveChangesAsync();
    }

    private async Task<WorkOrder> SeedWorkOrderAsync(
        string category,
        DateTimeOffset createdAt,
        DateTimeOffset primaryRegisteredAt,
        Guid? contractorId = null,
        Guid? assetId = null,
        WorkOrderStatus status = WorkOrderStatus.Assigned)
    {
        var now = createdAt;
        var contractor = contractorId ?? _contractorId;
        var workOrder = status == WorkOrderStatus.ManualReview
            ? WorkOrder.CreateForManualReview(
                primaryIncidentId: Guid.CreateVersion7(),
                categoryCode: category,
                cityCode: "PERM",
                assetId: assetId,
                latitude: 55.75,
                longitude: 37.61,
                projectionVersion: 1,
                reason: "Проверка дубликата",
                now: now)
            : WorkOrder.Assign(
                primaryIncidentId: Guid.CreateVersion7(),
                categoryCode: category,
                cityCode: "PERM",
                assetId: assetId,
                latitude: 55.75,
                longitude: 37.61,
                contractorId: contractor,
                projectionVersion: 1,
                slaPlan: new SlaPlan(Guid.CreateVersion7(), "Normal", 60, 480),
                triggerEventId: Guid.CreateVersion7(),
                now: now);

        if (status == WorkOrderStatus.Closed)
        {
            workOrder.Close(WorkOrderCloseReason.Cancelled, now.AddMinutes(1));
        }

        var primaryLink = WorkOrderIncident.LinkPrimary(
            workOrder.Id,
            workOrder.PrimaryIncidentId,
            category,
            workOrder.Latitude,
            workOrder.Longitude,
            assetId,
            primaryRegisteredAt,
            now);

        await using var dbContext = fixture.CreateContext();
        dbContext.WorkOrders.Add(workOrder);
        dbContext.WorkOrderIncidents.Add(primaryLink);
        await dbContext.SaveChangesAsync();
        return workOrder;
    }

    private static EventEnvelope<IncidentCreatedV1> CreateEnvelope(
        string category,
        DateTimeOffset registeredAt,
        Guid? assetId = null,
        double latitude = 55.75,
        double longitude = 37.61)
        => EventEnvelope<IncidentCreatedV1>.Create(
            new IncidentCreatedV1
            {
                IncidentId = Guid.CreateVersion7(),
                ReportId = Guid.CreateVersion7(),
                ResidentId = Guid.CreateVersion7(),
                CategoryCode = category,
                AssetId = assetId,
                Latitude = latitude,
                Longitude = longitude,
                RegisteredAt = registeredAt,
            },
            correlationId: Guid.CreateVersion7());

    private sealed class StubRoutingService(Guid contractorId) : IIncidentRoutingService
    {
        private readonly Guid _facilityId = Guid.CreateVersion7();

        public Guid ContractorId => contractorId;

        public int Calls { get; private set; }

        public Task<RoutingDecision> RouteAsync(
            string categoryCode,
            string? assetKindCode,
            double latitude,
            double longitude,
            CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new RoutingDecision(
                IsRouted: true,
                ContractorId: contractorId,
                FacilityId: _facilityId,
                ProjectionVersion: 1,
                Reason: "Тестовая маршрутизация",
                CityCode: "PERM"));
        }
    }

    private sealed class StubSlaRuleResolver : ISlaRuleResolver
    {
        public int Calls { get; private set; }

        public Task<SlaRuleResolution> ResolveAsync(
            string categoryCode,
            string cityCode,
            CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(SlaRuleResolution.Resolved(
                Guid.CreateVersion7(),
                "Normal",
                reactionMinutes: 60,
                resolutionMinutes: 480));
        }
    }
}
