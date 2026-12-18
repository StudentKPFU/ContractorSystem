using System.Net;
using System.Net.Http.Json;
using Contracts.Events;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Outbox;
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

/// <summary>
/// Проверяет переназначение состава исполнителей W-07 через HTTP.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class WorkOrderReassignmentApiTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly Guid _contractorId = Guid.CreateVersion7();
    private DispatchApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_reassignment_{Guid.CreateVersion7():N}",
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
    public async Task ReassignWorker_ReplacesAssignmentAndPublishesEvent()
    {
        var (workOrderId, oldWorkerId) = await SeedAcceptedWorkOrderWithWorkerAsync();
        var newWorkerId = Guid.CreateVersion7();
        await SeedWorkerAsync(newWorkerId, "Worker");

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/reassign/worker",
            JsonContent.Create(new { workerId = newWorkerId })));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<WorkOrderAssignmentResult>();
        Assert.NotNull(body?.Assignment);
        Assert.Equal("Worker", body.Assignment.TargetKind);
        var worker = Assert.Single(body.Assignment.Workers);
        Assert.Equal(newWorkerId, worker.WorkerId);
        Assert.Equal("Worker", worker.Role);

        var stored = await LoadWorkOrderAsync(workOrderId);
        Assert.NotNull(stored.CurrentAssignment);
        Assert.Equal(newWorkerId, stored.CurrentAssignment.Workers.Single().WorkerId);
        Assert.Equal(WorkOrderStatus.Accepted, stored.Status);
        Assert.Equal(3, stored.Version);
        Assert.Equal(1, stored.AssignmentVersion);
        Assert.Single(
            stored.Assignments,
            assignment => assignment.Status == WorkOrderAssignmentStatus.Superseded && assignment.Id != stored.CurrentAssignment.Id);
        Assert.Equal(oldWorkerId, stored.Assignments.Single(assignment => assignment.Status == WorkOrderAssignmentStatus.Superseded).Workers.Single().WorkerId);

        var envelope = await GetSingleEventAsync<WorkOrderWorkersReassignedV1>(workOrderId);
        Assert.Equal(workOrderId, envelope.Payload.WorkOrderId);
        Assert.Equal([newWorkerId], envelope.Payload.WorkerIds);
        Assert.Null(envelope.Payload.LeadWorkerId);
        Assert.Null(envelope.Payload.TeamId);
        Assert.Equal("Dispatcher", envelope.ActorRole);
    }

    [Fact]
    public async Task ReassignTeamMembers_ChangesLeadAndPublishesEvent()
    {
        var (workOrderId, _) = await SeedAcceptedWorkOrderWithWorkerAsync();
        var foremanId = Guid.CreateVersion7();
        var leadId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();
        var teamId = await SeedTeamAsync(foremanId, leadId, workerId, leadCanLead: true);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/reassign/team-members",
            JsonContent.Create(new
            {
                teamId,
                workerIds = new[] { leadId, workerId },
                leadWorkerId = leadId,
            })));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<WorkOrderAssignmentResult>();
        Assert.NotNull(body?.Assignment);
        Assert.Equal("TeamMembers", body.Assignment.TargetKind);
        Assert.Equal(teamId, body.Assignment.TeamId);
        Assert.Equal(2, body.Assignment.Workers.Count);
        Assert.Equal("LeadWorker", body.Assignment.Workers.Single(worker => worker.WorkerId == leadId).Role);

        var envelope = await GetSingleEventAsync<WorkOrderWorkersReassignedV1>(workOrderId);
        Assert.Equal(teamId, envelope.Payload.TeamId);
        Assert.Equal(leadId, envelope.Payload.LeadWorkerId);
        Assert.Equal(2, envelope.Payload.WorkerIds.Count);
        Assert.Contains(leadId, envelope.Payload.WorkerIds);
        Assert.Contains(workerId, envelope.Payload.WorkerIds);
    }

    [Fact]
    public async Task ReassignWholeCrew_UsesStaffForemanInEvent()
    {
        var (workOrderId, _) = await SeedAcceptedWorkOrderWithWorkerAsync();
        var foremanId = Guid.CreateVersion7();
        var leadId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();
        var teamId = await SeedTeamAsync(foremanId, leadId, workerId, leadCanLead: true);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/reassign/whole-crew",
            JsonContent.Create(new { teamId })));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<WorkOrderAssignmentResult>();
        Assert.NotNull(body?.Assignment);
        Assert.Equal("WholeCrew", body.Assignment.TargetKind);
        Assert.Equal(teamId, body.Assignment.TeamId);
        Assert.Equal(3, body.Assignment.Workers.Count);
        Assert.Equal("Foreman", body.Assignment.Workers.Single(worker => worker.WorkerId == foremanId).Role);

        var envelope = await GetSingleEventAsync<WorkOrderWorkersReassignedV1>(workOrderId);
        Assert.Equal(teamId, envelope.Payload.TeamId);
        Assert.Equal(foremanId, envelope.Payload.LeadWorkerId);
        Assert.Equal(3, envelope.Payload.WorkerIds.Count);
        Assert.Contains(foremanId, envelope.Payload.WorkerIds);
    }

    [Fact]
    public async Task ReassignSameComposition_IsIdempotent()
    {
        var (workOrderId, oldWorkerId) = await SeedAcceptedWorkOrderWithWorkerAsync();

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/reassign/worker",
            JsonContent.Create(new { workerId = oldWorkerId })));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await GetOutboxAsync(workOrderId));

        var stored = await LoadWorkOrderAsync(workOrderId);
        Assert.Single(stored.Assignments);
        Assert.Equal(oldWorkerId, stored.CurrentAssignment!.Workers.Single().WorkerId);
        Assert.Equal(2, stored.Version);
    }

    [Fact]
    public async Task ReassignWithoutActiveAssignment_ReturnsConflict()
    {
        var workOrderId = await SeedAcceptedWorkOrderAsync();
        var workerId = Guid.CreateVersion7();
        await SeedWorkerAsync(workerId, "Worker");

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/reassign/worker",
            JsonContent.Create(new { workerId })));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Empty(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task ReassignInProgress_IsAllowed()
    {
        var (workOrderId, _) = await SeedAcceptedWorkOrderWithWorkerAsync();
        await SetStatusAsync(workOrderId, WorkOrderStatus.InProgress);
        var newWorkerId = Guid.CreateVersion7();
        await SeedWorkerAsync(newWorkerId, "Worker");

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/reassign/worker",
            JsonContent.Create(new { workerId = newWorkerId })));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stored = await LoadWorkOrderAsync(workOrderId);
        Assert.Equal(WorkOrderStatus.InProgress, stored.Status);
        Assert.Equal(newWorkerId, stored.CurrentAssignment!.Workers.Single().WorkerId);
    }

    [Fact]
    public async Task ReassignWorker_ForeignOrganization_ReturnsForbidden()
    {
        var (workOrderId, _) = await SeedAcceptedWorkOrderWithWorkerAsync();
        var newWorkerId = Guid.CreateVersion7();
        await SeedWorkerAsync(newWorkerId, "Worker");

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/reassign/worker",
            JsonContent.Create(new { workerId = newWorkerId }),
            organizationId: Guid.CreateVersion7()));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ReassignTeamMembers_WithoutLeadCapability_ReturnsUnprocessableEntity()
    {
        var (workOrderId, _) = await SeedAcceptedWorkOrderWithWorkerAsync();
        var foremanId = Guid.CreateVersion7();
        var leadId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();
        var teamId = await SeedTeamAsync(foremanId, leadId, workerId, leadCanLead: false);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/reassign/team-members",
            JsonContent.Create(new
            {
                teamId,
                workerIds = new[] { leadId, workerId },
                leadWorkerId = leadId,
            })));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Empty(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task ReassignConcurrentSameWorker_CreatesSingleEvent()
    {
        var (workOrderId, _) = await SeedAcceptedWorkOrderWithWorkerAsync();
        var newWorkerId = Guid.CreateVersion7();
        await SeedWorkerAsync(newWorkerId, "Worker");

        var first = _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/reassign/worker",
            JsonContent.Create(new { workerId = newWorkerId })));
        var second = _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/reassign/worker",
            JsonContent.Create(new { workerId = newWorkerId })));

        var responses = await Task.WhenAll(first, second);

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Single(await GetOutboxAsync(workOrderId));
        var stored = await LoadWorkOrderAsync(workOrderId);
        Assert.Equal(newWorkerId, stored.CurrentAssignment!.Workers.Single().WorkerId);
    }

    [Fact]
    public async Task ReassignConcurrentDifferentWorkers_OneSucceedsOneConflicts()
    {
        var (workOrderId, _) = await SeedAcceptedWorkOrderWithWorkerAsync();
        var firstWorkerId = Guid.CreateVersion7();
        var secondWorkerId = Guid.CreateVersion7();
        await SeedWorkerAsync(firstWorkerId, "Worker");
        await SeedWorkerAsync(secondWorkerId, "Worker");

        var first = _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/reassign/worker",
            JsonContent.Create(new { workerId = firstWorkerId })));
        var second = _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/reassign/worker",
            JsonContent.Create(new { workerId = secondWorkerId })));

        var responses = await Task.WhenAll(first, second);

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Single(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task ReassignInDisallowedStatus_ReturnsConflict()
    {
        var (workOrderId, _) = await SeedAcceptedWorkOrderWithWorkerAsync();
        await SetStatusAsync(workOrderId, WorkOrderStatus.CompletionReview);
        var newWorkerId = Guid.CreateVersion7();
        await SeedWorkerAsync(newWorkerId, "Worker");

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/reassign/worker",
            JsonContent.Create(new { workerId = newWorkerId })));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Empty(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task ReassignWorker_WithoutWorker_ReturnsBadRequest()
    {
        var (workOrderId, _) = await SeedAcceptedWorkOrderWithWorkerAsync();

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/reassign/worker",
            JsonContent.Create(new { })));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await GetOutboxAsync(workOrderId));
    }

    private async Task<(Guid WorkOrderId, Guid WorkerId)> SeedAcceptedWorkOrderWithWorkerAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var now = DateTimeOffset.UtcNow;
        var workerId = Guid.CreateVersion7();
        var workOrder = CreateAcceptedWorkOrder(now);
        var assignment = WorkOrderAssignment.AssignToWorker(
            workOrder.Id,
            workOrder.ContractorId,
            workerId,
            now.AddSeconds(1));
        workOrder.AssignWorkers(assignment, now.AddSeconds(1));

        dbContext.WorkOrders.Add(workOrder);
        dbContext.WorkOrderAssignments.Add(assignment);
        await dbContext.SaveChangesAsync();

        return (workOrder.Id, workerId);
    }

    private async Task<Guid> SeedAcceptedWorkOrderAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var workOrder = CreateAcceptedWorkOrder(DateTimeOffset.UtcNow);
        dbContext.WorkOrders.Add(workOrder);
        await dbContext.SaveChangesAsync();
        return workOrder.Id;
    }

    private WorkOrder CreateAcceptedWorkOrder(DateTimeOffset now)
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
            slaPlan: new SlaPlan(
                SlaRuleId: Guid.CreateVersion7(),
                Priority: "Normal",
                ReactionMinutes: 60,
                ResolutionMinutes: 480),
            triggerEventId: Guid.CreateVersion7(),
            now: now);
        workOrder.Accept(Guid.CreateVersion7(), now);

        return workOrder;
    }

    private async Task SeedWorkerAsync(Guid workerId, string role)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        dbContext.WorkerProjections.Add(new WorkerProjection
        {
            Id = workerId,
            OrganizationId = _contractorId,
            DisplayName = $"Сотрудник {workerId:N}",
            Role = role,
            CanBeLead = role is "Foreman" or "Dispatcher",
            Status = "Active",
        });
        await dbContext.SaveChangesAsync();
    }

    private async Task<Guid> SeedTeamAsync(
        Guid foremanId,
        Guid leadId,
        Guid workerId,
        bool leadCanLead)
    {
        var teamId = Guid.CreateVersion7();

        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();

        dbContext.WorkerProjections.AddRange(
            new WorkerProjection
            {
                Id = foremanId,
                OrganizationId = _contractorId,
                DisplayName = "Бригадир",
                Role = "Foreman",
                CanBeLead = true,
                Status = "Active",
            },
            new WorkerProjection
            {
                Id = leadId,
                OrganizationId = _contractorId,
                DisplayName = "Старший исполнитель",
                Role = "Worker",
                CanBeLead = leadCanLead,
                Status = "Active",
            },
            new WorkerProjection
            {
                Id = workerId,
                OrganizationId = _contractorId,
                DisplayName = "Исполнитель",
                Role = "Worker",
                CanBeLead = false,
                Status = "Active",
            });

        dbContext.TeamProjections.Add(new TeamProjection
        {
            Id = teamId,
            OrganizationId = _contractorId,
            Name = "Бригада",
            Kind = "Crew",
            ForemanUserId = foremanId,
            MemberCount = 3,
            IsActive = true,
        });

        dbContext.TeamMemberProjections.AddRange(
            new TeamMemberProjection
            {
                TeamId = teamId,
                EmployeeId = foremanId,
                RoleInTeam = "Foreman",
                IsActive = true,
                JoinedAt = DateTimeOffset.UtcNow,
            },
            new TeamMemberProjection
            {
                TeamId = teamId,
                EmployeeId = leadId,
                RoleInTeam = "Worker",
                IsActive = true,
                JoinedAt = DateTimeOffset.UtcNow,
            },
            new TeamMemberProjection
            {
                TeamId = teamId,
                EmployeeId = workerId,
                RoleInTeam = "Worker",
                IsActive = true,
                JoinedAt = DateTimeOffset.UtcNow,
            });

        await dbContext.SaveChangesAsync();
        return teamId;
    }

    private async Task SetStatusAsync(Guid workOrderId, WorkOrderStatus status)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE work_order SET status = {status.ToString()} WHERE id = {workOrderId}");
    }

    private async Task<WorkOrder> LoadWorkOrderAsync(Guid workOrderId)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        return await dbContext.WorkOrders
            .AsNoTracking()
            .Include(item => item.Assignments)
            .ThenInclude(assignment => assignment.Workers)
            .SingleAsync(item => item.Id == workOrderId);
    }

    private async Task<EventEnvelope<TEvent>> GetSingleEventAsync<TEvent>(Guid workOrderId)
        where TEvent : class, IEventContract
    {
        var message = Assert.Single(await GetOutboxAsync(workOrderId));
        return EventSerializer.Deserialize<EventEnvelope<TEvent>>(message.Payload);
    }

    private async Task<IReadOnlyList<OutboxMessage>> GetOutboxAsync(Guid workOrderId)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var aggregateId = workOrderId.ToString();
        return await dbContext.Outbox
            .AsNoTracking()
            .Where(item => item.AggregateId == aggregateId)
            .OrderBy(item => item.Id)
            .ToListAsync();
    }

    private HttpRequestMessage CreateRequest(
        Guid workOrderId,
        HttpMethod method,
        string action,
        HttpContent content,
        Guid? organizationId = null)
    {
        var request = new HttpRequestMessage(
            method,
            $"/api/v1/work-orders/{workOrderId}{action}")
        {
            Content = content,
        };

        request.Headers.Add(TestAuthHandler.EmployeeIdHeader, Guid.CreateVersion7().ToString());
        request.Headers.Add(TestAuthHandler.OrganizationIdHeader, (organizationId ?? _contractorId).ToString());
        request.Headers.Add(TestAuthHandler.RolesHeader, "Dispatcher");

        return request;
    }
}
