using Contracts.Common;
using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Outbox;
using DispatchService.Application.Complaints;
using DispatchService.Application.Incidents;
using DispatchService.Application.WorkOrders;
using DispatchService.Domain.Complaints;
using DispatchService.Domain.Reviews;
using DispatchService.Domain.WorkOrders;
using DispatchService.Infrastructure.Incidents;
using DispatchService.Infrastructure.Persistence;
using DispatchService.Infrastructure.Projections;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Integration.Tests.WorkOrders;

/// <summary>Проверяет C-05 и диспетчерскую часть C-07.</summary>
[Collection(PostgresCollection.Name)]
public sealed class ResidentComplaintTests(WorkOrderDuplicateFixture fixture)
    : IClassFixture<WorkOrderDuplicateFixture>
{
    private static readonly DateTimeOffset BaseTime = DateTimeOffset.UtcNow.TruncateToMicroseconds();
    private readonly Guid _contractorId = Guid.CreateVersion7();
    private readonly Guid _dispatcherId = Guid.CreateVersion7();
    private readonly Guid _correctiveRuleId = Guid.CreateVersion7();
    private const string Category = "WATER";

    [Fact]
    public async Task Complaint_CreatesNewWorkOrderForOriginalContractorWithCopiedSlaSnapshot()
    {
        await PrepareAsync();
        var incidentId = Guid.CreateVersion7();
        var assetId = Guid.CreateVersion7();
        var source = await SeedResolvedSourceAsync(
            incidentId,
            "Ленина 10",
            latitude: 55.75,
            longitude: 37.61,
            assetId: assetId);
        var envelope = CreateEnvelope(source.Id, incidentId, comment: "  Работа не выполнена  ");

        await HandleAsync(envelope);

        await using var dbContext = fixture.CreateContext();
        var complaint = Assert.Single(await dbContext.ResidentComplaints.AsNoTracking().ToListAsync());
        Assert.Equal(source.Id, complaint.SourceWorkOrderId);
        Assert.Equal(incidentId, complaint.IncidentId);
        Assert.Equal(envelope.Payload.ResidentId, complaint.ResidentId);
        Assert.Equal("Работа не выполнена", complaint.Comment);
        Assert.Equal(envelope.Payload.DecidedAt, complaint.DecidedAt);
        Assert.True(envelope.Payload.DecidedAt <= complaint.ReceivedAt);
        Assert.Equal(envelope.EventId, complaint.SourceEventId);

        var workOrders = await dbContext.WorkOrders
            .AsNoTracking()
            .Include(workOrder => workOrder.SlaIntervals)
            .ToListAsync();
        var created = Assert.Single(workOrders, workOrder => workOrder.SourceComplaintId == complaint.Id);
        Assert.Equal(incidentId, created.PrimaryIncidentId);
        Assert.Equal(source.ContractorId, created.ContractorId);
        Assert.Equal(Category, created.CategoryCode);
        Assert.Equal("PERM", created.CityCode);
        Assert.Equal(assetId, created.AssetId);
        Assert.Equal(55.75, created.Latitude);
        Assert.Equal(37.61, created.Longitude);
        Assert.Equal("Ленина 10", created.AddressText);
        Assert.Equal(source.ProjectionVersion, created.ProjectionVersion);
        Assert.Equal(WorkOrderStatus.Assigned, created.Status);
        Assert.Equal(complaint.ReceivedAt, created.AssignedAt);
        Assert.Equal(complaint.ReceivedAt, created.CreatedAt);

        var interval = Assert.Single(created.SlaIntervals);
        Assert.Equal(1, interval.IntervalIndex);
        Assert.Equal(_correctiveRuleId, interval.SlaRuleId);
        Assert.Equal("High", interval.Priority);
        Assert.Equal(complaint.ReceivedAt, interval.StartedAt);
        Assert.Equal(TimeSpan.FromMinutes(30), interval.ReactionDeadline - interval.StartedAt);
        Assert.Equal(TimeSpan.FromMinutes(120), interval.ResolutionDeadline - interval.StartedAt);
        Assert.Equal(envelope.EventId, interval.TriggerEventId);
        Assert.Null(interval.StoppedAt);

        var primaryLink = await dbContext.WorkOrderIncidents
            .AsNoTracking()
            .SingleAsync(link => link.WorkOrderId == created.Id);
        Assert.Equal(WorkOrderIncidentLinkType.Primary, primaryLink.LinkType);
        Assert.Equal("Ленина 10", primaryLink.IncidentAddressText);

        var sourceAfter = await dbContext.WorkOrders.AsNoTracking().SingleAsync(workOrder => workOrder.Id == source.Id);
        Assert.Equal(WorkOrderStatus.Closed, sourceAfter.Status);
        Assert.Equal(WorkOrderCloseReason.Resolved, sourceAfter.CloseReason);

        var outbox = Assert.Single(await dbContext.Outbox.AsNoTracking().ToListAsync());
        Assert.Equal(EventTypeNames.WorkOrderAssigned, outbox.EventType);
        var assigned = EventSerializer.Deserialize<EventEnvelope<WorkOrderAssignedV1>>(outbox.Payload);
        Assert.Equal(created.Id, assigned.Payload.WorkOrderId);
        Assert.Equal(incidentId, assigned.Payload.IncidentId);
        Assert.Equal(envelope.CorrelationId, assigned.CorrelationId);
        Assert.Equal(envelope.EventId, assigned.CausationId);
        Assert.Equal(interval.SlaRuleId, assigned.Payload.SlaInterval!.SlaRuleId);
    }

    [Fact]
    public async Task Complaint_ForDuplicateIncident_UsesThatIncidentSnapshot()
    {
        await PrepareAsync();
        var primaryIncidentId = Guid.CreateVersion7();
        var disputedIncidentId = Guid.CreateVersion7();
        var source = await SeedResolvedSourceAsync(
            primaryIncidentId,
            "Ленина 10",
            latitude: 55.75,
            longitude: 37.61,
            withDuplicate: false);
        await AddDuplicateAsync(
            source,
            disputedIncidentId,
            "Садовая 20",
            latitude: 55.76,
            longitude: 37.62);
        var envelope = CreateEnvelope(source.Id, disputedIncidentId);

        await HandleAsync(envelope);

        await using var dbContext = fixture.CreateContext();
        var created = await dbContext.WorkOrders
            .AsNoTracking()
            .SingleAsync(workOrder => workOrder.SourceComplaintId != null);
        Assert.Equal(disputedIncidentId, created.PrimaryIncidentId);
        Assert.Equal("Садовая 20", created.AddressText);
        Assert.Equal(55.76, created.Latitude);
        Assert.Equal(37.62, created.Longitude);
    }

    [Fact]
    public async Task Complaint_UsesCurrentTimeForDuplicateWindowAndLinksActiveWorkOrder()
    {
        await PrepareAsync();
        var sourceIncidentId = Guid.CreateVersion7();
        var source = await SeedResolvedSourceAsync(
            sourceIncidentId,
            "Старая заявка",
            latitude: 55.75,
            longitude: 37.61,
            registeredAt: BaseTime.AddDays(-10));
        var candidateIncidentId = Guid.CreateVersion7();
        var candidate = await SeedActiveCandidateAsync(
            candidateIncidentId,
            registeredAt: BaseTime.AddHours(-1));
        var envelope = CreateEnvelope(source.Id, sourceIncidentId);

        await HandleAsync(envelope);

        await using var dbContext = fixture.CreateContext();
        var complaint = Assert.Single(await dbContext.ResidentComplaints.AsNoTracking().ToListAsync());
        Assert.Equal(source.Id, complaint.SourceWorkOrderId);
        Assert.Equal(2, await dbContext.WorkOrders.CountAsync());
        Assert.False(await dbContext.WorkOrders.AnyAsync(workOrder => workOrder.SourceComplaintId != null));
        Assert.Empty(await dbContext.Outbox.AsNoTracking().ToListAsync());

        var link = await dbContext.WorkOrderIncidents
            .AsNoTracking()
            .SingleAsync(item => item.WorkOrderId == candidate.Id && item.IncidentId == sourceIncidentId);
        Assert.Equal(WorkOrderIncidentLinkType.Duplicate, link.LinkType);
        Assert.Contains("расстоянию", link.LinkReason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Complaint_RepeatedEventOrSameDecision_IsProcessedOnce()
    {
        await PrepareAsync();
        var incidentId = Guid.CreateVersion7();
        var source = await SeedResolvedSourceAsync(incidentId, "Ленина 10");
        var first = CreateEnvelope(source.Id, incidentId);
        var second = EventEnvelope<ResidentDecisionReceivedV1>.Create(
            first.Payload,
            first.CorrelationId);

        await HandleAsync(first);
        await HandleAsync(first);
        await HandleAsync(second);

        await using var dbContext = fixture.CreateContext();
        Assert.Single(await dbContext.ResidentComplaints.AsNoTracking().ToListAsync());
        Assert.Equal(2, await dbContext.WorkOrders.CountAsync());
        Assert.Single(await dbContext.Outbox.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Complaint_ForNotResolvedSource_IsIgnored()
    {
        await PrepareAsync();
        var incidentId = Guid.CreateVersion7();
        var source = await SeedSourceAsync(incidentId, close: false);
        var envelope = CreateEnvelope(source.Id, incidentId);

        await HandleAsync(envelope);

        await using var dbContext = fixture.CreateContext();
        Assert.Empty(await dbContext.ResidentComplaints.AsNoTracking().ToListAsync());
        Assert.Equal(1, await dbContext.WorkOrders.CountAsync());
        Assert.Empty(await dbContext.Outbox.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task RejectComplaintDerivedWorkOrder_TransitionsToManualReviewAndStopsSla()
    {
        await PrepareAsync();
        var incidentId = Guid.CreateVersion7();
        var source = await SeedResolvedSourceAsync(incidentId, "Ленина 10");
        await HandleAsync(CreateEnvelope(source.Id, incidentId));

        Guid createdId;
        await using (var dbContext = fixture.CreateContext())
        {
            createdId = (await dbContext.WorkOrders.AsNoTracking().SingleAsync(
                workOrder => workOrder.SourceComplaintId != null)).Id;
        }

        await using (var dbContext = fixture.CreateContext())
        {
            var handler = new RejectWorkOrderHandler(
                dbContext,
                new OutboxWriter(dbContext));
            await handler.Handle(
                new RejectWorkOrderCommand(
                    createdId,
                    _dispatcherId,
                    source.ContractorId,
                    "Dispatcher",
                    "  Не согласны с претензией  ",
                    Guid.CreateVersion7()),
                CancellationToken.None);
        }

        await using (var dbContext = fixture.CreateContext())
        {
            var rejected = await dbContext.WorkOrders
                .AsNoTracking()
                .Include(workOrder => workOrder.SlaIntervals)
                .SingleAsync(workOrder => workOrder.Id == createdId);
            Assert.Equal(WorkOrderStatus.ManualReview, rejected.Status);
            Assert.NotNull(rejected.SourceComplaintId);
            Assert.Equal(_dispatcherId, rejected.RejectedBy);
            Assert.Equal("Не согласны с претензией", rejected.RejectionReason);
            Assert.NotNull(rejected.RejectedAt);
            var interval = Assert.Single(rejected.SlaIntervals);
            Assert.NotNull(interval.StoppedAt);
            Assert.Equal(SlaStopReason.ManualReview, interval.StopReason);
            var manualReview = await dbContext.ManualReviews.AsNoTracking().SingleAsync();
            Assert.Equal(ManualReviewKind.ResidentDispute, manualReview.Kind);
            Assert.Equal("Не согласны с претензией", manualReview.Reason);
            Assert.Null(manualReview.ResidentComment);

            var rejectedEvent = await dbContext.Outbox
                .AsNoTracking()
                .SingleAsync(message => message.EventType == EventTypeNames.WorkOrderRejectedByContractor);
            var envelope = EventSerializer.Deserialize<EventEnvelope<WorkOrderRejectedByContractorV1>>(
                rejectedEvent.Payload);
            Assert.Equal(createdId, envelope.Payload.WorkOrderId);
            Assert.Equal("Не согласны с претензией", envelope.Payload.Reason);
        }
    }

    [Fact]
    public async Task ComplaintWorkOrder_IsMarkedInListAndExposesCommentInCard()
    {
        await PrepareAsync();
        var incidentId = Guid.CreateVersion7();
        var source = await SeedResolvedSourceAsync(incidentId, "Ленина 10");
        var envelope = CreateEnvelope(source.Id, incidentId, comment: "Не устранено");
        await HandleAsync(envelope);

        await using var dbContext = fixture.CreateContext();
        var createdId = (await dbContext.WorkOrders.AsNoTracking().SingleAsync(
            workOrder => workOrder.SourceComplaintId != null)).Id;
        var query = new WorkOrderReadQuery(dbContext, new EmptyDisplayQuery());
        var actor = new WorkOrderActor(_dispatcherId, source.ContractorId, WorkOrderActorRole.Dispatcher);

        var card = await query.GetCardAsync(createdId, actor, CancellationToken.None);
        Assert.NotNull(card.Complaint);
        Assert.Equal(source.Id, card.Complaint!.SourceWorkOrderId);
        Assert.Equal("Не устранено", card.Complaint.Comment);
        Assert.Equal(envelope.Payload.DecidedAt, card.Complaint.DecidedAt);

        var page = await query.GetDispatcherListAsync(
            new WorkOrderListFilter(
                null, null, null, null, null, null, null, null, null, null, null, null, null, 1, 20, null, null),
            actor,
            CancellationToken.None);
        Assert.True(Assert.Single(page.Items).IsResidentComplaint);
    }

    private async Task PrepareAsync()
    {
        await fixture.ResetAsync();
        await using var dbContext = fixture.CreateContext();
        dbContext.CategoryProjections.Add(new CategoryProjection
        {
            Code = Category,
            Name = Category,
            DefaultPriority = "Normal",
            DuplicateWindowHours = 24,
            DuplicateRadiusMeters = 50,
            IsActive = true,
        });
        await dbContext.SaveChangesAsync();
    }

    private async Task<WorkOrder> SeedResolvedSourceAsync(
        Guid incidentId,
        string address,
        double latitude = 55.75,
        double longitude = 37.61,
        Guid? assetId = null,
        DateTimeOffset? registeredAt = null,
        bool withDuplicate = true)
    {
        var source = await SeedSourceAsync(
            incidentId,
            close: true,
            address,
            latitude,
            longitude,
            assetId,
            registeredAt ?? BaseTime.AddDays(-10));
        if (withDuplicate)
        {
            await AddDuplicateAsync(
                source,
                Guid.CreateVersion7(),
                address,
                latitude,
                longitude);
        }

        return source;
    }

    private async Task<WorkOrder> SeedSourceAsync(
        Guid incidentId,
        bool close,
        string address = "Ленина 10",
        double latitude = 55.75,
        double longitude = 37.61,
        Guid? assetId = null,
        DateTimeOffset? registeredAt = null)
    {
        var startedAt = BaseTime.AddDays(-10);
        var workOrder = WorkOrder.Assign(
            primaryIncidentId: incidentId,
            categoryCode: Category,
            cityCode: "PERM",
            assetId: assetId,
            latitude: latitude,
            longitude: longitude,
            contractorId: _contractorId,
            projectionVersion: 7,
            slaPlan: new SlaPlan(_correctiveRuleId, "High", 30, 120),
            triggerEventId: Guid.CreateVersion7(),
            now: startedAt,
            addressText: address);

        if (close)
        {
            workOrder.Close(WorkOrderCloseReason.Resolved, startedAt.AddHours(1));
        }

        await using var dbContext = fixture.CreateContext();
        dbContext.WorkOrders.Add(workOrder);
        dbContext.WorkOrderIncidents.Add(WorkOrderIncident.LinkPrimary(
            workOrder.Id,
            incidentId,
            Category,
            latitude,
            longitude,
            assetId,
            registeredAt ?? startedAt,
            startedAt,
            address));
        await dbContext.SaveChangesAsync();
        return workOrder;
    }

    private async Task AddDuplicateAsync(
        WorkOrder workOrder,
        Guid incidentId,
        string address,
        double latitude,
        double longitude)
    {
        await using var dbContext = fixture.CreateContext();
        dbContext.WorkOrderIncidents.Add(WorkOrderIncident.LinkDuplicate(
            workOrder.Id,
            incidentId,
            Category,
            latitude,
            longitude,
            incidentAssetId: null,
            incidentRegisteredAt: BaseTime.AddDays(-10),
            reason: "Тестовый дубликат",
            now: BaseTime.AddDays(-10),
            incidentAddressText: address));
        await dbContext.SaveChangesAsync();
    }

    private async Task<WorkOrder> SeedActiveCandidateAsync(Guid incidentId, DateTimeOffset registeredAt)
    {
        var workOrder = WorkOrder.Assign(
            primaryIncidentId: incidentId,
            categoryCode: Category,
            cityCode: "PERM",
            assetId: null,
            latitude: 55.75,
            longitude: 37.61,
            contractorId: _contractorId,
            projectionVersion: 7,
            slaPlan: new SlaPlan(Guid.CreateVersion7(), "Normal", 60, 480),
            triggerEventId: Guid.CreateVersion7(),
            now: registeredAt);
        await using var dbContext = fixture.CreateContext();
        dbContext.WorkOrders.Add(workOrder);
        dbContext.WorkOrderIncidents.Add(WorkOrderIncident.LinkPrimary(
            workOrder.Id,
            incidentId,
            Category,
            workOrder.Latitude,
            workOrder.Longitude,
            null,
            registeredAt,
            registeredAt,
            "Садовая 20"));
        await dbContext.SaveChangesAsync();
        return workOrder;
    }

    private async Task HandleAsync(EventEnvelope<ResidentDecisionReceivedV1> envelope)
    {
        await using var dbContext = fixture.CreateContext();
        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var handler = new ResidentDecisionReceivedHandler(
            dbContext,
            new OutboxWriter(dbContext),
            new WorkOrderDuplicateResolver(
                dbContext,
                NullLogger<WorkOrderDuplicateResolver>.Instance),
            new PostgresWorkOrderCategoryLock(dbContext),
            NullLogger<ResidentDecisionReceivedHandler>.Instance);

        await handler.HandleAsync(envelope, CancellationToken.None);
        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private static EventEnvelope<ResidentDecisionReceivedV1> CreateEnvelope(
        Guid sourceWorkOrderId,
        Guid incidentId,
        string? comment = null)
        => EventEnvelope<ResidentDecisionReceivedV1>.Create(
            new ResidentDecisionReceivedV1
            {
                IncidentId = incidentId,
                SourceWorkOrderId = sourceWorkOrderId,
                ResidentId = Guid.CreateVersion7(),
                Decision = "Rejected",
                Comment = comment,
                DecidedAt = BaseTime.AddMinutes(-1),
            },
            correlationId: Guid.CreateVersion7());

    private sealed class EmptyDisplayQuery : IWorkOrderDisplayQuery
    {
        public Task<IReadOnlyDictionary<Guid, string>> GetWorkerNamesAsync(
            IReadOnlyCollection<Guid> workerIds,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

        public Task<IReadOnlyDictionary<Guid, string>> GetTeamNamesAsync(
            IReadOnlyCollection<Guid> teamIds,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

        public Task<IReadOnlyDictionary<Guid, string>> GetOrganizationNamesAsync(
            IReadOnlyCollection<Guid> organizationIds,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
    }
}
