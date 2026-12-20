using System.Net;
using System.Net.Http.Json;
using DispatchService.Application.WorkOrders;
using DispatchService.Domain.WorkOrders;
using DispatchService.Infrastructure.Persistence;
using DispatchService.Infrastructure.Projections;
using Integration.Tests.Fixtures;
using Integration.Tests.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integration.Tests.Dispatch;

/// <summary>Проверяет ролевые списки, фильтры, пагинацию и карточку W-11 через HTTP.</summary>
[Collection(PostgresCollection.Name)]
public sealed class WorkOrderReadApiTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly Guid _contractorId = Guid.CreateVersion7();
    private readonly Guid _otherContractorId = Guid.CreateVersion7();
    private readonly Guid _workerId = Guid.CreateVersion7();
    private readonly Guid _teamId = Guid.CreateVersion7();
    private DispatchApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_read_{Guid.CreateVersion7():N}",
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
    public async Task DispatcherList_ScopesByOrganizationAndAcceptance()
    {
        var seed = await SeedAsync();

        var active = await GetListAsync("/api/v1/work-orders?scope=active", _contractorId, "Dispatcher");
        var acceptance = await GetListAsync(
            "/api/v1/work-orders?scope=acceptance",
            _contractorId,
            "Dispatcher");
        var history = await GetListAsync(
            "/api/v1/work-orders?scope=history",
            _contractorId,
            "Dispatcher");

        Assert.Equal(HttpStatusCode.OK, active.StatusCode);
        var activePage = await active.Content.ReadFromJsonAsync<PagedResult<WorkOrderListItem>>();
        Assert.Equal(4, activePage!.TotalCount);
        Assert.DoesNotContain(activePage.Items, item => item.ContractorId == _otherContractorId);
        Assert.DoesNotContain(activePage.Items, item => item.Id == seed.ManualReviewId);

        var acceptancePage = await acceptance.Content.ReadFromJsonAsync<PagedResult<WorkOrderListItem>>();
        Assert.Equal(seed.AssignedId, Assert.Single(acceptancePage!.Items).Id);

        var historyPage = await history.Content.ReadFromJsonAsync<PagedResult<WorkOrderListItem>>();
        Assert.Equal(seed.ClosedId, Assert.Single(historyPage!.Items).Id);
    }

    [Fact]
    public async Task WorkerList_ReturnsOnlyOwnActiveAndCompletedAssignments()
    {
        var seed = await SeedAsync();

        var active = await GetListAsync("/api/v1/me/work-orders?scope=active", _workerId, "Worker");
        var history = await GetListAsync("/api/v1/me/work-orders?scope=history", _workerId, "Foreman");

        Assert.Equal(HttpStatusCode.OK, active.StatusCode);
        var activePage = await active.Content.ReadFromJsonAsync<PagedResult<MyWorkOrderListItem>>();
        Assert.Equal(3, activePage!.TotalCount);
        Assert.All(activePage.Items, item =>
        {
            Assert.NotEqual(seed.AssignedId, item.Id);
            Assert.NotEqual(seed.ClosedId, item.Id);
        });
        Assert.All(activePage.Items, item => Assert.NotNull(item.MyRole));

        var historyPage = await history.Content.ReadFromJsonAsync<PagedResult<MyWorkOrderListItem>>();
        Assert.Equal(seed.ClosedId, Assert.Single(historyPage!.Items).Id);
        Assert.Equal("Accepted", historyPage.Items[0].LatestCompletionStatus);
    }

    [Fact]
    public async Task WorkerList_ExtraneousAssignmentFilters_ReturnsBadRequest()
    {
        await SeedAsync();

        var response = await GetListAsync(
            $"/api/v1/me/work-orders?workerId={Guid.CreateVersion7()}",
            _workerId,
            "Worker");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CityAdminList_SeesAllOrganizationsAndManualReview()
    {
        var seed = await SeedAsync();

        var response = await GetListAsync(
            "/api/v1/city/work-orders?scope=active",
            Guid.CreateVersion7(),
            "CityAdmin",
            includeOrganization: false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<PagedResult<WorkOrderListItem>>();
        Assert.Equal(6, page!.TotalCount);
        Assert.Contains(page.Items, item => item.ContractorId == _otherContractorId);
        Assert.Contains(page.Items, item => item.Id == seed.ManualReviewId);
        Assert.Contains(page.Items, item => item.ContractorName == "UK Other");
        Assert.Contains(page.Items, item => item.Id == seed.ReviewId);
    }

    [Fact]
    public async Task List_PaginatesAndFiltersByStatusAndAddress()
    {
        await SeedAsync();

        var page = await GetListAsync(
            "/api/v1/work-orders?scope=all&page=1&pageSize=2",
            _contractorId,
            "Dispatcher");
        var pageBody = await page.Content.ReadFromJsonAsync<PagedResult<WorkOrderListItem>>();
        Assert.Equal(2, pageBody!.Items.Count);
        Assert.Equal(5, pageBody.TotalCount);
        Assert.Equal(3, pageBody.TotalPages);

        var review = await GetListAsync(
            "/api/v1/work-orders?scope=all&status=CompletionReview",
            _contractorId,
            "Dispatcher");
        var reviewBody = await review.Content.ReadFromJsonAsync<PagedResult<WorkOrderListItem>>();
        Assert.Equal("CompletionReview", Assert.Single(reviewBody!.Items).Status);

        var search = await GetListAsync(
            "/api/v1/work-orders?scope=all&search=Lenina%201",
            _contractorId,
            "Dispatcher");
        Assert.Equal(HttpStatusCode.OK, search.StatusCode);
        var searchBody = await search.Content.ReadFromJsonAsync<PagedResult<WorkOrderListItem>>();
        Assert.Equal("Lenina 1", Assert.Single(searchBody!.Items).AddressText);
    }

    [Fact]
    public async Task DispatcherList_OverdueAndAssignmentFilters_Work()
    {
        var seed = await SeedAsync();

        var overdue = await GetListAsync(
            "/api/v1/work-orders?scope=active&overdue=true",
            _contractorId,
            "Dispatcher");
        var overdueBody = await overdue.Content.ReadFromJsonAsync<PagedResult<WorkOrderListItem>>();
        Assert.Equal(seed.AssignedId, Assert.Single(overdueBody!.Items).Id);

        var unassigned = await GetListAsync(
            "/api/v1/work-orders?scope=active&assignmentState=Unassigned",
            _contractorId,
            "Dispatcher");
        var unassignedBody = await unassigned.Content.ReadFromJsonAsync<PagedResult<WorkOrderListItem>>();
        Assert.Equal(seed.AssignedId, Assert.Single(unassignedBody!.Items).Id);

        var byWorker = await GetListAsync(
            $"/api/v1/work-orders?scope=active&workerId={_workerId}",
            _contractorId,
            "Dispatcher");
        var byWorkerBody = await byWorker.Content.ReadFromJsonAsync<PagedResult<WorkOrderListItem>>();
        Assert.Equal(3, byWorkerBody!.TotalCount);

        var completed = await GetListAsync(
            "/api/v1/work-orders?scope=history&assignmentState=Completed",
            _contractorId,
            "Dispatcher");
        var completedBody = await completed.Content.ReadFromJsonAsync<PagedResult<WorkOrderListItem>>();
        Assert.Equal(seed.ClosedId, Assert.Single(completedBody!.Items).Id);

        var submitted = await GetListAsync(
            "/api/v1/work-orders?scope=all&completionStatus=Submitted",
            _contractorId,
            "Dispatcher");
        var submittedBody = await submitted.Content.ReadFromJsonAsync<PagedResult<WorkOrderListItem>>();
        Assert.Equal(seed.ReviewId, Assert.Single(submittedBody!.Items).Id);
    }

    [Fact]
    public async Task DispatcherList_EnrichesAssignmentNames()
    {
        var seed = await SeedAsync();

        var response = await GetListAsync("/api/v1/work-orders?scope=all", _contractorId, "Dispatcher");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<PagedResult<WorkOrderListItem>>();
        var accepted = Assert.Single(page!.Items, item => item.Id == seed.AcceptedId);
        Assert.NotNull(accepted.Assignment);
        Assert.Equal("Crew 1", accepted.Assignment!.TeamName);
        Assert.Equal("Ivan Petrov", Assert.Single(accepted.Assignment.WorkerNames!));
    }

    [Fact]
    public async Task DispatcherSummary_CountsByScope()
    {
        await SeedAsync();

        var response = await GetListAsync("/api/v1/work-orders/summary", _contractorId, "Dispatcher");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var summary = await response.Content.ReadFromJsonAsync<WorkOrderSummary>();
        Assert.Equal(new WorkOrderSummary(4, 1, 1, 5), summary);
    }

    [Fact]
    public async Task DispatcherSummary_WorkerForbidden()
    {
        await SeedAsync();

        var response = await GetListAsync("/api/v1/work-orders/summary", _workerId, "Worker");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Card_EnrichesFioTeamAndAddress_ForDispatcher()
    {
        var seed = await SeedAsync();

        var response = await GetCardAsync(
            seed.AcceptedId,
            Guid.CreateVersion7(),
            "Dispatcher",
            _contractorId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var card = await response.Content.ReadFromJsonAsync<WorkOrderView>();
        Assert.Equal("Lenina 2", card!.AddressText);
        Assert.Equal("UK Test", card.ContractorName);
        Assert.NotNull(card.Assignment);
        Assert.Equal("Crew 1", card.Assignment!.TeamName);
        Assert.Equal("Ivan Petrov", Assert.Single(card.Assignment.Workers).DisplayName);
        Assert.Single(card.Assignments!);
        Assert.Single(card.SlaIntervals!);
    }

    [Fact]
    public async Task Card_IncludesCompletionHistoryAndNames()
    {
        var seed = await SeedAsync();

        var response = await GetCardAsync(
            seed.ClosedId,
            Guid.CreateVersion7(),
            "Dispatcher",
            _contractorId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var card = await response.Content.ReadFromJsonAsync<WorkOrderView>();
        var assignment = Assert.Single(card!.Assignments!);
        Assert.Equal("Completed", assignment.Status);
        Assert.NotNull(assignment.ClosedAt);
        Assert.Equal("Crew 1", assignment.TeamName);
        Assert.Equal("Ivan Petrov", Assert.Single(assignment.Workers).DisplayName);
        var completion = Assert.Single(card.Completions!);
        Assert.Equal("Accepted", completion.Status);
        Assert.Equal("Ivan Petrov", completion.SubmittedByName);
        Assert.Single(card.SlaIntervals!);
    }

    [Fact]
    public async Task Card_WorkerCanReadAssignedButNotForeign()
    {
        var seed = await SeedAsync();

        var assigned = await GetCardAsync(
            seed.AcceptedId,
            _workerId,
            "Worker",
            _contractorId);
        var unassigned = await GetCardAsync(
            seed.AssignedId,
            _workerId,
            "Worker",
            _contractorId);
        var foreign = await GetCardAsync(
            seed.OtherOrgId,
            _workerId,
            "Worker",
            _contractorId);

        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, unassigned.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
    }

    [Fact]
    public async Task Card_CityAdminCanReadAnyNaryadWithoutOrganization()
    {
        var seed = await SeedAsync();

        var response = await GetCardAsync(
            seed.ManualReviewId,
            Guid.CreateVersion7(),
            "CityAdmin",
            organizationId: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task List_InvalidPagingAndScope_ReturnBadRequest()
    {
        await SeedAsync();

        var invalidPage = await GetListAsync(
            "/api/v1/work-orders?page=0",
            _contractorId,
            "Dispatcher");
        var invalidWorkerScope = await GetListAsync(
            "/api/v1/me/work-orders?scope=acceptance",
            _workerId,
            "Worker");
        var invalidCityScope = await GetListAsync(
            "/api/v1/city/work-orders?scope=acceptance",
            Guid.CreateVersion7(),
            "CityAdmin",
            includeOrganization: false);

        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidWorkerScope.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidCityScope.StatusCode);
    }

    private async Task<SeedIds> SeedAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var now = DateTimeOffset.UtcNow.AddMinutes(-10);

        var assigned = CreateAssigned(now.AddHours(-20), "Lenina 1");
        var accepted = CreateAccepted(now, "Lenina 2", withAssignment: true);
        var inProgress = CreateAccepted(now, "Lenina 3", withAssignment: true);
        inProgress.StartWork(now.AddSeconds(1));
        var review = CreateAccepted(now, "Lenina 4", withAssignment: true);
        review.StartWork(now.AddSeconds(1));
        var reviewCompletion = SubmitCompletion(review, now.AddSeconds(2));
        var closed = CreateAccepted(now, "Lenina 5", withAssignment: true);
        closed.StartWork(now.AddSeconds(1));
        var closedCompletion = SubmitCompletion(closed, now.AddSeconds(2));
        var closedAssignment = Assert.Single(closed.Assignments);
        closedCompletion.Accept(Guid.CreateVersion7(), now.AddSeconds(3));
        closedAssignment.Complete(now.AddSeconds(3));
        closed.Close(WorkOrderCloseReason.Resolved, now.AddSeconds(3));

        var otherOrg = WorkOrder.Assign(
            primaryIncidentId: Guid.CreateVersion7(),
            categoryCode: "WATER",
            cityCode: "PERM",
            assetId: null,
            latitude: 55.75,
            longitude: 37.61,
            contractorId: _otherContractorId,
            projectionVersion: 1,
            slaPlan: SlaPlan("Normal"),
            triggerEventId: Guid.CreateVersion7(),
            now: now,
            addressText: "Other street 1");
        otherOrg.Accept(Guid.CreateVersion7(), now);

        var manualReview = WorkOrder.CreateForManualReview(
            primaryIncidentId: Guid.CreateVersion7(),
            categoryCode: "WATER",
            cityCode: "PERM",
            assetId: null,
            latitude: 55.75,
            longitude: 37.61,
            projectionVersion: 1,
            reason: "No contractor",
            now: now,
            addressText: "Manual 1");

        var assignments = new[]
        {
            accepted.CurrentAssignment!,
            inProgress.CurrentAssignment!,
            review.CurrentAssignment!,
            closed.CurrentAssignment!,
        };
        var completions = new[] { reviewCompletion, closedCompletion };

        dbContext.WorkOrders.AddRange(
            assigned,
            accepted,
            inProgress,
            review,
            closed,
            otherOrg,
            manualReview);
        dbContext.WorkOrderAssignments.AddRange(assignments);
        dbContext.WorkCompletions.AddRange(completions);
        dbContext.WorkerProjections.Add(new WorkerProjection
        {
            Id = _workerId,
            OrganizationId = _contractorId,
            DisplayName = "Ivan Petrov",
            Role = "Worker",
            CanBeLead = true,
            Status = "Active",
        });
        dbContext.TeamProjections.Add(new TeamProjection
        {
            Id = _teamId,
            OrganizationId = _contractorId,
            Name = "Crew 1",
            Kind = "Crew",
            ForemanUserId = null,
            MemberCount = 1,
            IsActive = true,
        });
        dbContext.OrganizationProjections.AddRange(
            new OrganizationProjection
            {
                Id = _contractorId,
                Code = "ORG-1",
                CityCode = "PERM",
                OrganizationTypeCode = "UK",
                LegalName = "UK Test",
                Status = "Active",
            },
            new OrganizationProjection
            {
                Id = _otherContractorId,
                Code = "ORG-2",
                CityCode = "PERM",
                OrganizationTypeCode = "UK",
                LegalName = "UK Other",
                Status = "Active",
            });
        await dbContext.SaveChangesAsync();

        return new SeedIds(
            assigned.Id,
            accepted.Id,
            inProgress.Id,
            review.Id,
            closed.Id,
            otherOrg.Id,
            manualReview.Id);
    }

    private WorkOrder CreateAccepted(
        DateTimeOffset now,
        string address,
        bool withAssignment)
    {
        var workOrder = WorkOrder.Assign(
            primaryIncidentId: Guid.CreateVersion7(),
            categoryCode: "WATER",
            cityCode: "PERM",
            assetId: null,
            latitude: 55.75,
            longitude: 37.61,
            contractorId: _contractorId,
            projectionVersion: 1,
            slaPlan: SlaPlan("Normal"),
            triggerEventId: Guid.CreateVersion7(),
            now: now,
            addressText: address);
        workOrder.Accept(Guid.CreateVersion7(), now);

        if (withAssignment)
        {
            var assignment = WorkOrderAssignment.AssignToTeamMembers(
                workOrder.Id,
                workOrder.ContractorId,
                _teamId,
                [_workerId],
                _workerId,
                now.AddSeconds(1));
            workOrder.AssignWorkers(assignment, now.AddSeconds(1));
        }

        return workOrder;
    }

    private WorkOrder CreateAssigned(DateTimeOffset now, string address)
        => WorkOrder.Assign(
            primaryIncidentId: Guid.CreateVersion7(),
            categoryCode: "WATER",
            cityCode: "PERM",
            assetId: null,
            latitude: 55.75,
            longitude: 37.61,
            contractorId: _contractorId,
            projectionVersion: 1,
            slaPlan: SlaPlan("Normal"),
            triggerEventId: Guid.CreateVersion7(),
            now: now,
            addressText: address);

    private WorkCompletion SubmitCompletion(WorkOrder workOrder, DateTimeOffset now)
    {
        var completion = WorkCompletion.Submit(
            workOrder.Id,
            _workerId,
            leadWorkerId: _workerId,
            note: "Done",
            attachmentIds: [Guid.CreateVersion7()],
            submittedAt: now);
        workOrder.SubmitCompletion(completion, now);
        return completion;
    }

    private static SlaPlan SlaPlan(string priority)
        => new(
            SlaRuleId: Guid.CreateVersion7(),
            Priority: priority,
            ReactionMinutes: 60,
            ResolutionMinutes: 480);

    private Task<HttpResponseMessage> GetListAsync(
        string path,
        Guid actorId,
        string role,
        Guid? contractorId = null,
        bool includeOrganization = true)
        => SendAsync(
            path,
            actorId,
            role,
            includeOrganization ? contractorId ?? _contractorId : null);

    private Task<HttpResponseMessage> GetCardAsync(
        Guid workOrderId,
        Guid actorId,
        string role,
        Guid? organizationId)
        => SendAsync(
            $"/api/v1/work-orders/{workOrderId}",
            actorId,
            role,
            organizationId);

    private async Task<HttpResponseMessage> SendAsync(
        string path,
        Guid actorId,
        string role,
        Guid? organizationId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add(TestAuthHandler.EmployeeIdHeader, actorId.ToString());
        request.Headers.Add(TestAuthHandler.RolesHeader, role);
        if (organizationId is { } org)
        {
            request.Headers.Add(TestAuthHandler.OrganizationIdHeader, org.ToString());
        }

        return await _client.SendAsync(request);
    }

    private sealed record SeedIds(
        Guid AssignedId,
        Guid AcceptedId,
        Guid InProgressId,
        Guid ReviewId,
        Guid ClosedId,
        Guid OtherOrgId,
        Guid ManualReviewId);
}
