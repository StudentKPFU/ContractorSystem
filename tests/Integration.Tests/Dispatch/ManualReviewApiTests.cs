using System.Net;
using System.Net.Http.Json;
using Contracts.Common;
using Contracts.Events;
using Contracts.Events.WorkOrder;
using DispatchService.Application.ManualReviews;
using DispatchService.Application.WorkOrders;
using DispatchService.Domain.Reviews;
using DispatchService.Domain.WorkOrders;
using DispatchService.Infrastructure.Persistence;
using DispatchService.Infrastructure.Projections;
using Integration.Tests.Fixtures;
using Integration.Tests.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integration.Tests.Dispatch;

/// <summary>Проверяет очередь, карточку и решения мэрии по ручному разбору.</summary>
[Collection(PostgresCollection.Name)]
public sealed class ManualReviewApiTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly Guid _contractorId = Guid.CreateVersion7();
    private readonly Guid _otherContractorId = Guid.CreateVersion7();
    private readonly Guid _dispatcherId = Guid.CreateVersion7();
    private DispatchApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_manual_review_{Guid.CreateVersion7():N}",
            CancellationToken.None);
        _factory = new DispatchApiFactory(connectionString);
        _client = _factory.CreateClient();
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Rework_ResidentDispute_ReusesWorkOrderAndOpensNextSlaInterval()
    {
        var seed = await SeedReviewAsync(ManualReviewKind.ResidentDispute, withDuplicate: true);
        var nowBefore = DateTimeOffset.UtcNow;

        var response = await DecideAsync(seed.ReviewId, "Rework", "Житель прав", contractorId: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ManualReviewDecisionResult>();
        Assert.NotNull(result);
        Assert.Equal(seed.WorkOrderId, result!.ResultWorkOrderId);
        Assert.Equal("Decided", result.Status);

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var workOrder = await dbContext.WorkOrders
            .AsNoTracking()
            .Include(item => item.SlaIntervals)
            .SingleAsync(item => item.Id == seed.WorkOrderId);
        Assert.Equal(WorkOrderStatus.Assigned, workOrder.Status);
        Assert.Null(workOrder.AcceptedAt);
        Assert.Null(workOrder.RejectedAt);
        Assert.Equal(2, workOrder.SlaIntervals.Count);
        var active = Assert.Single(workOrder.SlaIntervals, interval => interval.IsActive);
        Assert.Equal(2, active.IntervalIndex);
        Assert.True(active.StartedAt >= nowBefore);
        Assert.All(workOrder.SlaIntervals.Where(interval => !interval.IsActive), interval =>
            Assert.Equal(SlaStopReason.ManualReview, interval.StopReason));
        Assert.Single(await dbContext.WorkOrders.AsNoTracking().ToListAsync());

        var review = await dbContext.ManualReviews.AsNoTracking().SingleAsync();
        Assert.Equal(ManualReviewStatus.Decided, review.Status);
        Assert.Equal(ManualReviewDecision.Rework, review.Decision);
        Assert.Equal("Житель прав", review.DecisionReason);
        Assert.NotEqual(Guid.Empty, review.DecidedBy);

        var outbox = await dbContext.Outbox.AsNoTracking()
            .Where(message => message.AggregateId == seed.WorkOrderId.ToString())
            .ToListAsync();
        Assert.Equal(2, outbox.Count);
        Assert.DoesNotContain(outbox, message => message.EventType == EventTypeNames.WorkOrderClosed);
        var decisionMessage = Assert.Single(
            outbox,
            message => message.EventType == EventTypeNames.ManualReviewDecisionRecorded);
        var decision = EventSerializer.Deserialize<EventEnvelope<ManualReviewDecisionRecordedV1>>(decisionMessage.Payload);
        Assert.Equal(2, decision.Payload.IncidentIds.Count);
        Assert.Contains(seed.DuplicateIncidentId, decision.Payload.IncidentIds);
        var assignedMessage = Assert.Single(
            outbox,
            message => message.EventType == EventTypeNames.WorkOrderAssigned);
        var assigned = EventSerializer.Deserialize<EventEnvelope<WorkOrderAssignedV1>>(assignedMessage.Payload);
        Assert.Equal(seed.WorkOrderId, assigned.Payload.WorkOrderId);
        Assert.Equal(2, assigned.Payload.SlaInterval!.IntervalIndex);

        var repeated = await DecideAsync(seed.ReviewId, "Rework", "Житель прав", contractorId: null);
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        var opposite = await DecideAsync(seed.ReviewId, "CancelIncident", "Передумали", contractorId: null);
        Assert.Equal(HttpStatusCode.Conflict, opposite.StatusCode);
        Assert.Equal(2, await dbContext.Outbox.AsNoTracking().CountAsync());
    }

    [Fact]
    public async Task Reassign_ContractorRejected_ClosesOldAndCreatesReplacementWithAllIncidents()
    {
        await SeedEligibleOrganizationAsync(_otherContractorId, "PERM");
        var seed = await SeedReviewAsync(ManualReviewKind.ContractorRejected, withDuplicate: true);

        var response = await DecideAsync(
            seed.ReviewId,
            "ReassignContractor",
            "Передаём профильной организации",
            _otherContractorId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ManualReviewDecisionResult>();
        Assert.NotNull(result);
        Assert.NotNull(result!.ResultWorkOrderId);
        Assert.NotEqual(seed.WorkOrderId, result.ResultWorkOrderId);

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var workOrders = await dbContext.WorkOrders
            .AsNoTracking()
            .Include(item => item.SlaIntervals)
            .ToListAsync();
        var old = Assert.Single(workOrders, item => item.Id == seed.WorkOrderId);
        Assert.Equal(WorkOrderStatus.Closed, old.Status);
        Assert.Equal(WorkOrderCloseReason.Reassigned, old.CloseReason);

        var replacement = Assert.Single(workOrders, item => item.Id == result.ResultWorkOrderId);
        Assert.Equal(_otherContractorId, replacement.ContractorId);
        Assert.Equal(WorkOrderStatus.Assigned, replacement.Status);
        Assert.Equal(seed.PrimaryIncidentId, replacement.PrimaryIncidentId);
        Assert.Single(replacement.SlaIntervals);
        Assert.Equal(1, replacement.SlaIntervals.Single().IntervalIndex);

        var newLinks = await dbContext.WorkOrderIncidents.AsNoTracking()
            .Where(link => link.WorkOrderId == replacement.Id)
            .ToListAsync();
        Assert.Equal(2, newLinks.Count);
        Assert.Single(newLinks, link => link.LinkType == WorkOrderIncidentLinkType.Primary);
        Assert.Contains(newLinks, link => link.IncidentId == seed.DuplicateIncidentId);

        var outbox = await dbContext.Outbox.AsNoTracking().ToListAsync();
        Assert.Equal(3, outbox.Count);
        var closed = Assert.Single(outbox, message => message.EventType == EventTypeNames.WorkOrderClosed);
        var closedEnvelope = EventSerializer.Deserialize<EventEnvelope<WorkOrderClosedV1>>(closed.Payload);
        Assert.Equal(seed.WorkOrderId, closedEnvelope.Payload.WorkOrderId);
        Assert.Equal("Reassigned", closedEnvelope.Payload.CloseReason);
        Assert.Equal(2, closedEnvelope.Payload.IncidentIds.Count);
    }

    [Fact]
    public async Task Decision_UnsupportedKindOrContractor_ReturnsBadRequestWithoutChanges()
    {
        await SeedEligibleOrganizationAsync(_otherContractorId, "PERM");
        var seed = await SeedReviewAsync(ManualReviewKind.ContractorRejected);

        var rework = await DecideAsync(seed.ReviewId, "Rework", "Нельзя", contractorId: null);
        Assert.Equal(HttpStatusCode.BadRequest, rework.StatusCode);
        var sameContractor = await DecideAsync(
            seed.ReviewId,
            "ReassignContractor",
            "Нельзя",
            _contractorId);
        Assert.Equal(HttpStatusCode.BadRequest, sameContractor.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var review = await dbContext.ManualReviews.AsNoTracking().SingleAsync();
        Assert.Equal(ManualReviewStatus.Open, review.Status);
        Assert.Equal(WorkOrderStatus.ManualReview, (await dbContext.WorkOrders.AsNoTracking().SingleAsync()).Status);
        Assert.Empty(await dbContext.Outbox.AsNoTracking().ToListAsync());
    }

    [Theory]
    [InlineData("ConfirmCompletion")]
    [InlineData("CancelIncident")]
    public async Task ClosingDecision_ClosesComplaintWorkOrderAndDoesNotCreateReplacement(string decision)
    {
        var seed = await SeedReviewAsync(ManualReviewKind.ResidentDispute);

        var response = await DecideAsync(seed.ReviewId, decision, "Решение мэрии", contractorId: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ManualReviewDecisionResult>();
        Assert.NotNull(result);
        Assert.Null(result!.ResultWorkOrderId);

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var workOrder = await dbContext.WorkOrders.AsNoTracking().SingleAsync();
        Assert.Equal(WorkOrderStatus.Closed, workOrder.Status);
        Assert.Equal(WorkOrderCloseReason.Cancelled, workOrder.CloseReason);
        Assert.Equal(ManualReviewStatus.Decided, (await dbContext.ManualReviews.AsNoTracking().SingleAsync()).Status);

        var outbox = await dbContext.Outbox.AsNoTracking().ToListAsync();
        Assert.Equal(2, outbox.Count);
        Assert.Contains(outbox, message => message.EventType == EventTypeNames.WorkOrderClosed);
        Assert.Contains(outbox, message => message.EventType == EventTypeNames.ManualReviewDecisionRecorded);
        Assert.DoesNotContain(outbox, message => message.EventType == EventTypeNames.WorkOrderAssigned);
    }

    [Fact]
    public async Task ListAndCard_CityAdminSeesReview_DispatcherGetsForbidden()
    {
        var seed = await SeedReviewAsync(ManualReviewKind.ResidentDispute, withDuplicate: true);

        var forbidden = await SendAsync(HttpMethod.Get, "/api/v1/city/manual-reviews", "Dispatcher");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var listResponse = await SendAsync(HttpMethod.Get, "/api/v1/city/manual-reviews", "CityAdmin");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var page = await listResponse.Content.ReadFromJsonAsync<PagedResult<ManualReviewListItem>>();
        Assert.Equal(seed.ReviewId, Assert.Single(page!.Items).Id);

        var cardResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/v1/city/manual-reviews/{seed.ReviewId}",
            "CityAdmin");
        Assert.Equal(HttpStatusCode.OK, cardResponse.StatusCode);
        var card = await cardResponse.Content.ReadFromJsonAsync<ManualReviewView>();
        Assert.NotNull(card);
        Assert.Equal("ResidentDispute", card!.Kind);
        Assert.Equal("Житель не согласен", card.Reason);
        Assert.Equal("Не устранено", card.ResidentComment);
        Assert.Contains("Rework", card.AllowedDecisions);
        Assert.Equal(2, card.IncidentIds.Count);
    }

    [Fact]
    public async Task CityWorkOrderCard_CityAdminSeesFullCard()
    {
        var seed = await SeedReviewAsync(ManualReviewKind.ResidentDispute, withDuplicate: true);

        var response = await SendAsync(
            HttpMethod.Get,
            $"/api/v1/city/work-orders/{seed.WorkOrderId}",
            "CityAdmin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var card = await response.Content.ReadFromJsonAsync<WorkOrderView>();
        Assert.NotNull(card);
        Assert.Equal(seed.WorkOrderId, card!.Id);
        Assert.Equal(seed.PrimaryIncidentId, card.PrimaryIncidentId);
    }

    [Fact]
    public async Task Other_WithoutSla_ReassignResolvesCurrentNorm()
    {
        await SeedEligibleOrganizationAsync(_otherContractorId, "PERM");
        await SeedSlaAsync();
        var seed = await SeedReviewAsync(ManualReviewKind.Other, withSla: false);

        var response = await DecideAsync(
            seed.ReviewId,
            "ReassignContractor",
            "Назначаем организацию",
            _otherContractorId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ManualReviewDecisionResult>();
        Assert.NotNull(result?.ResultWorkOrderId);

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var replacement = await dbContext.WorkOrders
            .AsNoTracking()
            .Include(item => item.SlaIntervals)
            .SingleAsync(item => item.Id == result.ResultWorkOrderId);
        Assert.Equal(WorkOrderStatus.Assigned, replacement.Status);
        var interval = Assert.Single(replacement.SlaIntervals);
        Assert.Equal(SlaRuleId, interval.SlaRuleId);
        Assert.Equal(TimeSpan.FromMinutes(45), interval.ReactionDeadline - interval.StartedAt);
    }

    private static readonly Guid SlaRuleId = Guid.Parse("018f0000-0000-7000-8000-000000000040");

    private async Task<ReviewSeed> SeedReviewAsync(
        ManualReviewKind kind,
        bool withDuplicate = false,
        bool withSla = true)
    {
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        var primaryIncidentId = Guid.CreateVersion7();
        var duplicateIncidentId = Guid.CreateVersion7();
        WorkOrder workOrder;
        if (withSla)
        {
            workOrder = WorkOrder.Assign(
                primaryIncidentId: primaryIncidentId,
                categoryCode: "WATER",
                cityCode: "PERM",
                assetId: null,
                latitude: 55.75,
                longitude: 37.61,
                contractorId: _contractorId,
                projectionVersion: 1,
                slaPlan: new SlaPlan(Guid.CreateVersion7(), "Normal", 60, 480),
                triggerEventId: Guid.CreateVersion7(),
                now: now.AddHours(-2),
                addressText: "Ленина 10");
            if (kind != ManualReviewKind.Other)
            {
                workOrder.RejectByContractor(_dispatcherId, "Причина отказа", now.AddHours(-1));
            }
        }
        else
        {
            workOrder = WorkOrder.CreateForManualReview(
                primaryIncidentId: primaryIncidentId,
                categoryCode: "WATER",
                cityCode: "PERM",
                assetId: null,
                latitude: 55.75,
                longitude: 37.61,
                projectionVersion: 1,
                reason: "Не найден ответственный",
                now: now.AddHours(-2),
                addressText: "Ленина 10");
        }

        var links = new List<WorkOrderIncident>
        {
            WorkOrderIncident.LinkPrimary(
                workOrder.Id,
                primaryIncidentId,
                "WATER",
                55.75,
                37.61,
                null,
                now.AddDays(-1),
                now.AddHours(-2),
                "Ленина 10"),
        };
        if (withDuplicate)
        {
            links.Add(WorkOrderIncident.LinkDuplicate(
                workOrder.Id,
                duplicateIncidentId,
                "WATER",
                55.76,
                37.62,
                null,
                now.AddDays(-1),
                "Дубликат",
                now.AddHours(-2),
                "Ленина 12"));
        }

        var review = ManualReview.Open(
            workOrder.Id,
            primaryIncidentId,
            kind,
            kind == ManualReviewKind.ResidentDispute ? "Житель не согласен" : "Причина отказа",
            kind == ManualReviewKind.ResidentDispute ? "Не устранено" : null,
            now.AddMinutes(-30));

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        dbContext.WorkOrders.Add(workOrder);
        dbContext.WorkOrderIncidents.AddRange(links);
        dbContext.ManualReviews.Add(review);
        await dbContext.SaveChangesAsync();
        return new ReviewSeed(workOrder.Id, primaryIncidentId, duplicateIncidentId, review.Id);
    }

    private async Task SeedEligibleOrganizationAsync(Guid organizationId, string cityCode)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        dbContext.OrganizationTypeProjections.Add(new OrganizationTypeProjection
        {
            Code = "ManagementCompany",
            Name = "УК",
            CanOwnCoverage = true,
            CanReceiveFromDispatch = true,
            IsActive = true,
        });
        dbContext.OrganizationProjections.Add(new OrganizationProjection
        {
            Id = organizationId,
            Code = $"org-{organizationId:N}"[..24],
            CityCode = cityCode,
            OrganizationTypeCode = "ManagementCompany",
            LegalName = "ООО Новая УК",
            Status = "Active",
            IsIndependentCrew = false,
        });
        await dbContext.SaveChangesAsync();
    }

    private async Task SeedSlaAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        dbContext.CategoryProjections.Add(new CategoryProjection
        {
            Code = "WATER",
            Name = "Вода",
            DefaultPriority = "Normal",
            DuplicateWindowHours = 24,
            DuplicateRadiusMeters = 50,
            IsActive = true,
        });
        dbContext.SlaRuleProjections.Add(new SlaRuleProjection
        {
            Id = SlaRuleId,
            CategoryCode = "WATER",
            CityCode = "PERM",
            Priority = "Normal",
            ReactionMinutes = 45,
            ResolutionMinutes = 240,
            IsActive = true,
        });
        await dbContext.SaveChangesAsync();
    }

    private async Task<HttpResponseMessage> DecideAsync(
        Guid reviewId,
        string decision,
        string reason,
        Guid? contractorId)
        => await SendAsync(
            HttpMethod.Post,
            $"/api/v1/city/manual-reviews/{reviewId}/decide",
            "CityAdmin",
            new { decision, reason, newContractorId = contractorId });

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        string role,
        object? body = null)
    {
        var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        request.Headers.Add(TestAuthHandler.EmployeeIdHeader, Guid.CreateVersion7().ToString());
        request.Headers.Add(TestAuthHandler.OrganizationIdHeader, _contractorId.ToString());
        request.Headers.Add(TestAuthHandler.RolesHeader, role);
        return await _client.SendAsync(request);
    }

    private sealed record ReviewSeed(
        Guid WorkOrderId,
        Guid PrimaryIncidentId,
        Guid DuplicateIncidentId,
        Guid ReviewId);
}
