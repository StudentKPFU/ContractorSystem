using System.Net;
using System.Net.Http.Json;
using Contracts.Events;
using Contracts.Events.WorkOrder;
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
/// Проверяет первичное назначение исполнителей W-04…W-06 через HTTP.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class WorkOrderAssignmentApiTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly Guid _contractorId = Guid.CreateVersion7();
    private DispatchApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_assignment_{Guid.CreateVersion7():N}",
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
    public async Task AssignWorker_AcceptsActiveWorkerAndPublishesEvent()
    {
        var workOrderId = await SeedAcceptedWorkOrderAsync();
        var workerId = Guid.CreateVersion7();
        await SeedWorkerAsync(workerId, role: "Worker");

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/worker",
            JsonContent.Create(new { workerId })));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<WorkOrderAssignmentResult>();
        Assert.NotNull(body);
        Assert.NotNull(body.Assignment);
        Assert.Equal("Worker", body.Assignment.TargetKind);
        Assert.Null(body.Assignment.TeamId);
        var worker = Assert.Single(body.Assignment.Workers);
        Assert.Equal(workerId, worker.WorkerId);
        Assert.Equal("Worker", worker.Role);

        var stored = await LoadWorkOrderAsync(workOrderId);
        Assert.NotNull(stored.CurrentAssignment);
        Assert.Equal(2, stored.Version);
        Assert.Equal(1, stored.AssignmentVersion);
        Assert.Equal(WorkOrderStatus.Accepted, stored.Status);

        var envelope = await GetSingleEventAsync<WorkOrderAssignedToWorkerV1>(workOrderId);
        Assert.Equal(workOrderId, envelope.Payload.WorkOrderId);
        Assert.Equal(_contractorId, envelope.Payload.ContractorId);
        Assert.Equal(workerId, envelope.Payload.WorkerId);
        Assert.Null(envelope.Payload.TeamId);
        Assert.Equal("Dispatcher", envelope.ActorRole);
    }

    [Fact]
    public async Task AssignWorker_SameRequestTwice_IsIdempotent()
    {
        var workOrderId = await SeedAcceptedWorkOrderAsync();
        var workerId = Guid.CreateVersion7();
        await SeedWorkerAsync(workerId, role: "Worker");
        var content = JsonContent.Create(new { workerId });

        var first = await _client.SendAsync(CreateRequest(workOrderId, HttpMethod.Post, "/assignments/worker", content));
        var secondContent = JsonContent.Create(new { workerId });
        var second = await _client.SendAsync(CreateRequest(workOrderId, HttpMethod.Post, "/assignments/worker", secondContent));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Single(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task AssignWorker_ConcurrentRequests_CreateSingleAssignmentAndEvent()
    {
        var workOrderId = await SeedAcceptedWorkOrderAsync();
        var workerId = Guid.CreateVersion7();
        await SeedWorkerAsync(workerId, role: "Worker");

        var first = _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/worker",
            JsonContent.Create(new { workerId })));
        var second = _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/worker",
            JsonContent.Create(new { workerId })));

        var responses = await Task.WhenAll(first, second);

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Single(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task AssignTeamMembers_WithNonForemanLead_PublishesPartialTeamEvent()
    {
        var workOrderId = await SeedAcceptedWorkOrderAsync();
        var foremanId = Guid.CreateVersion7();
        var leadId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();
        var teamId = await SeedTeamAsync(foremanId, leadId, workerId, foremanCanLead: true, leadCanLead: true);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/team-members",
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
        Assert.Equal("Worker", body.Assignment.Workers.Single(worker => worker.WorkerId == workerId).Role);

        var envelope = await GetSingleEventAsync<WorkOrderAssignedToTeamMembersV1>(workOrderId);
        Assert.Equal(teamId, envelope.Payload.TeamId);
        Assert.Equal(leadId, envelope.Payload.LeadWorkerId);
        Assert.Equal(2, envelope.Payload.WorkerIds.Count);
        Assert.Contains(leadId, envelope.Payload.WorkerIds);
        Assert.Contains(workerId, envelope.Payload.WorkerIds);
    }

    [Fact]
    public async Task AssignTeamMembers_WholeTeamWithNonForemanLead_IsAllowed()
    {
        var workOrderId = await SeedAcceptedWorkOrderAsync();
        var foremanId = Guid.CreateVersion7();
        var leadId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();
        var teamId = await SeedTeamAsync(foremanId, leadId, workerId, foremanCanLead: true, leadCanLead: true);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/team-members",
            JsonContent.Create(new
            {
                teamId,
                workerIds = new[] { foremanId, leadId, workerId },
                leadWorkerId = leadId,
            })));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<WorkOrderAssignmentResult>();
        Assert.NotNull(body?.Assignment);
        Assert.Equal(3, body.Assignment.Workers.Count);
        Assert.Equal("LeadWorker", body.Assignment.Workers.Single(worker => worker.WorkerId == leadId).Role);
        Assert.Equal("Worker", body.Assignment.Workers.Single(worker => worker.WorkerId == foremanId).Role);
    }

    [Fact]
    public async Task AssignTeamMembers_SingleWorkerWithLead_IsAllowed()
    {
        var workOrderId = await SeedAcceptedWorkOrderAsync();
        var foremanId = Guid.CreateVersion7();
        var leadId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();
        var teamId = await SeedTeamAsync(foremanId, leadId, workerId, foremanCanLead: true, leadCanLead: true);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/team-members",
            JsonContent.Create(new
            {
                teamId,
                workerIds = new[] { leadId },
                leadWorkerId = leadId,
            })));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<WorkOrderAssignmentResult>();
        Assert.NotNull(body?.Assignment);
        var worker = Assert.Single(body.Assignment.Workers);
        Assert.Equal(leadId, worker.WorkerId);
        Assert.Equal("LeadWorker", worker.Role);
    }

    [Fact]
    public async Task AssignTeamMembers_WithoutLeadCapability_ReturnsUnprocessableEntity()
    {
        var workOrderId = await SeedAcceptedWorkOrderAsync();
        var foremanId = Guid.CreateVersion7();
        var leadId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();
        var teamId = await SeedTeamAsync(foremanId, leadId, workerId, foremanCanLead: true, leadCanLead: false);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/team-members",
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
    public async Task AssignWholeCrew_UsesStaffForeman()
    {
        var workOrderId = await SeedAcceptedWorkOrderAsync();
        var foremanId = Guid.CreateVersion7();
        var leadId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();
        var teamId = await SeedTeamAsync(foremanId, leadId, workerId, foremanCanLead: true, leadCanLead: true);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/whole-crew",
            JsonContent.Create(new { teamId })));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<WorkOrderAssignmentResult>();
        Assert.NotNull(body?.Assignment);
        Assert.Equal("WholeCrew", body.Assignment.TargetKind);
        Assert.Equal(3, body.Assignment.Workers.Count);
        Assert.Equal("Foreman", body.Assignment.Workers.Single(worker => worker.WorkerId == foremanId).Role);
        Assert.All(
            body.Assignment.Workers.Where(worker => worker.WorkerId != foremanId),
            worker => Assert.Equal("Worker", worker.Role));

        var envelope = await GetSingleEventAsync<WorkOrderAssignedToWholeCrewV1>(workOrderId);
        Assert.Equal(foremanId, envelope.Payload.ForemanId);
        Assert.Equal(3, envelope.Payload.WorkerIds.Count);
        Assert.Contains(foremanId, envelope.Payload.WorkerIds);
    }

    [Fact]
    public async Task AssignWholeCrew_WithoutForeman_ReturnsUnprocessableEntity()
    {
        var workOrderId = await SeedAcceptedWorkOrderAsync();
        var teamId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();

        using (var scope = _factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
            await SeedWorkerAsync(dbContext, workerId, role: "Worker");
            dbContext.TeamProjections.Add(new TeamProjection
            {
                Id = teamId,
                OrganizationId = _contractorId,
                Name = "Бригада без бригадира",
                Kind = "Crew",
                ForemanUserId = null,
                MemberCount = 1,
                IsActive = true,
            });
            dbContext.TeamMemberProjections.Add(new TeamMemberProjection
            {
                TeamId = teamId,
                EmployeeId = workerId,
                RoleInTeam = "Worker",
                IsActive = true,
                JoinedAt = DateTimeOffset.UtcNow,
            });
            await dbContext.SaveChangesAsync();
        }

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/whole-crew",
            JsonContent.Create(new { teamId })));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Empty(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task AssignWorker_ForeignOrganization_ReturnsForbidden()
    {
        var workOrderId = await SeedAcceptedWorkOrderAsync();
        var workerId = Guid.CreateVersion7();
        await SeedWorkerAsync(workerId, role: "Worker");

        var request = CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/worker",
            JsonContent.Create(new { workerId }),
            organizationId: Guid.CreateVersion7());

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AssignWorker_BeforeAccept_ReturnsConflict()
    {
        var workOrderId = await SeedWorkOrderAsync(accept: false);
        var workerId = Guid.CreateVersion7();
        await SeedWorkerAsync(workerId, role: "Worker");

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            HttpMethod.Post,
            "/assignments/worker",
            JsonContent.Create(new { workerId })));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Empty(await GetOutboxAsync(workOrderId));
    }

    private async Task<Guid> SeedAcceptedWorkOrderAsync()
        => await SeedWorkOrderAsync(accept: true);

    private async Task<Guid> SeedWorkOrderAsync(bool accept)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var now = DateTimeOffset.UtcNow;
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

        if (accept)
        {
            workOrder.Accept(Guid.CreateVersion7(), now);
        }

        dbContext.WorkOrders.Add(workOrder);
        await dbContext.SaveChangesAsync();
        return workOrder.Id;
    }

    private async Task SeedWorkerAsync(Guid workerId, string role)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        await SeedWorkerAsync(dbContext, workerId, role);
        await dbContext.SaveChangesAsync();
    }

    private async Task SeedWorkerAsync(DispatchDbContext dbContext, Guid workerId, string role)
    {
        dbContext.WorkerProjections.Add(new WorkerProjection
        {
            Id = workerId,
            OrganizationId = _contractorId,
            DisplayName = $"Сотрудник {workerId:N}",
            Role = role,
            CanBeLead = role is "Foreman" or "Dispatcher",
            Status = "Active",
        });
        await Task.CompletedTask;
    }

    private async Task<Guid> SeedTeamAsync(
        Guid foremanId,
        Guid leadId,
        Guid workerId,
        bool foremanCanLead,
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
                CanBeLead = foremanCanLead,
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
        var outbox = await GetOutboxAsync(workOrderId);
        var message = Assert.Single(outbox);
        var envelope = EventSerializer.Deserialize<EventEnvelope<TEvent>>(message.Payload);

        return envelope;
    }

    private async Task<IReadOnlyList<Contracts.Messaging.Outbox.OutboxMessage>> GetOutboxAsync(Guid workOrderId)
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
