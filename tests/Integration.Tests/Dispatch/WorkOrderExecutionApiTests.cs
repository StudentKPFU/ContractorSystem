using System.Net;
using System.Net.Http.Json;
using Contracts.Events;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Outbox;
using DispatchService.Application.WorkOrders;
using DispatchService.Domain.WorkOrders;
using DispatchService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Integration.Tests.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integration.Tests.Dispatch;

/// <summary>
/// Проверяет W-08 (начало работ) и W-09 (отчёт о выполнении) через HTTP.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class WorkOrderExecutionApiTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly Guid _contractorId = Guid.CreateVersion7();
    private DispatchApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_execution_{Guid.CreateVersion7():N}",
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
    public async Task StartWork_SingleWorker_TransitionsAndPublishesEvent()
    {
        var actorId = Guid.CreateVersion7();
        var workOrderId = await SeedWorkerAssignmentAsync(actorId, started: false);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            "start",
            actorId,
            "Worker"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<WorkOrderStateResult>();
        Assert.Equal("InProgress", body!.Status);

        var stored = await LoadWorkOrderAsync(workOrderId);
        Assert.Equal(WorkOrderStatus.InProgress, stored.Status);
        Assert.Equal(3, stored.Version);
        var envelope = await GetSingleEventAsync<WorkStartedV1>(workOrderId);
        Assert.Equal(workOrderId, envelope.Payload.WorkOrderId);
        Assert.Equal(actorId, envelope.Payload.StartedBy);
        Assert.Null(envelope.Payload.WorkerIds);
        Assert.Equal("Worker", envelope.ActorRole);
    }

    [Fact]
    public async Task StartWork_GroupAssignment_PublishesWholeCrew()
    {
        var leadId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();
        var workOrderId = await SeedTeamAssignmentAsync(leadId, workerId, started: false);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            "start",
            workerId,
            "Worker"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var envelope = await GetSingleEventAsync<WorkStartedV1>(workOrderId);
        Assert.Equal(2, envelope.Payload.WorkerIds!.Count);
        Assert.Contains(leadId, envelope.Payload.WorkerIds);
        Assert.Contains(workerId, envelope.Payload.WorkerIds);
    }

    [Fact]
    public async Task StartWork_Repeated_IsIdempotent()
    {
        var actorId = Guid.CreateVersion7();
        var workOrderId = await SeedWorkerAssignmentAsync(actorId, started: false);

        var first = await _client.SendAsync(CreateRequest(workOrderId, "start", actorId, "Worker"));
        var second = await _client.SendAsync(CreateRequest(workOrderId, "start", actorId, "Worker"));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Single(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task StartWork_ConcurrentRequests_CreateSingleEvent()
    {
        var actorId = Guid.CreateVersion7();
        var workOrderId = await SeedWorkerAssignmentAsync(actorId, started: false);

        var first = _client.SendAsync(CreateRequest(workOrderId, "start", actorId, "Worker"));
        var second = _client.SendAsync(CreateRequest(workOrderId, "start", actorId, "Worker"));

        var responses = await Task.WhenAll(first, second);

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Single(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task StartWork_ForeignOrganization_ReturnsForbidden()
    {
        var actorId = Guid.CreateVersion7();
        var workOrderId = await SeedWorkerAssignmentAsync(actorId, started: false);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            "start",
            actorId,
            "Worker",
            organizationId: Guid.CreateVersion7()));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task StartWork_UnassignedWorker_ReturnsForbidden()
    {
        var workOrderId = await SeedWorkerAssignmentAsync(Guid.CreateVersion7(), started: false);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            "start",
            Guid.CreateVersion7(),
            "Worker"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task StartWork_WithoutAssignment_ReturnsConflict()
    {
        var workOrderId = await SeedAcceptedWorkOrderAsync();

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            "start",
            Guid.CreateVersion7(),
            "Worker"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task SubmitCompletion_SoleWorker_CreatesCompletionAndPublishesEvent()
    {
        var actorId = Guid.CreateVersion7();
        var workOrderId = await SeedWorkerAssignmentAsync(actorId, started: true);
        var firstAttachment = Guid.CreateVersion7();
        var secondAttachment = Guid.CreateVersion7();

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            actorId,
            "Worker",
            JsonContent.Create(new
            {
                attachmentIds = new[] { secondAttachment, firstAttachment },
                note = "  Работы выполнены  ",
            })));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<WorkOrderCompletionResult>();
        Assert.Equal("CompletionReview", body!.WorkOrderStatus);
        Assert.Equal("Submitted", body.CompletionStatus);

        var stored = await LoadWorkOrderAsync(workOrderId);
        Assert.Equal(WorkOrderStatus.CompletionReview, stored.Status);
        Assert.Equal(4, stored.Version);
        var completion = Assert.Single(stored.Completions);
        Assert.Equal(2, completion.Attachments.Count);
        Assert.Equal(actorId, completion.SubmittedBy);
        Assert.Null(completion.LeadWorkerId);
        Assert.Equal("Работы выполнены", completion.Note);

        var envelope = await GetSingleEventAsync<WorkCompletionSubmittedV1>(workOrderId);
        Assert.Equal(workOrderId, envelope.Payload.WorkOrderId);
        Assert.Equal(actorId, envelope.Payload.SubmittedBy);
        Assert.Null(envelope.Payload.LeadWorkerId);
        Assert.Equal(2, envelope.Payload.AttachmentIds.Count);
        Assert.Equal("Работы выполнены", envelope.Payload.Note);
    }

    [Fact]
    public async Task SubmitCompletion_TeamLead_UsesLeadWorkerAndAllowsSubmission()
    {
        var leadId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();
        var workOrderId = await SeedTeamAssignmentAsync(leadId, workerId, started: true);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            leadId,
            "Worker",
            JsonContent.Create(new { attachmentIds = new[] { Guid.CreateVersion7() }, note = (string?)null })));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<WorkOrderCompletionResult>();
        Assert.Equal("CompletionReview", body!.WorkOrderStatus);

        var envelope = await GetSingleEventAsync<WorkCompletionSubmittedV1>(workOrderId);
        Assert.Equal(leadId, envelope.Payload.LeadWorkerId);
        Assert.Single(envelope.Payload.AttachmentIds);
    }

    [Fact]
    public async Task SubmitCompletion_WithoutAttachments_ReturnsUnprocessableEntity()
    {
        var actorId = Guid.CreateVersion7();
        var workOrderId = await SeedWorkerAssignmentAsync(actorId, started: true);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            actorId,
            "Worker",
            JsonContent.Create(new { attachmentIds = Array.Empty<Guid>() })));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Empty(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task SubmitCompletion_RegularGroupWorker_ReturnsForbidden()
    {
        var leadId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();
        var workOrderId = await SeedTeamAssignmentAsync(leadId, workerId, started: true);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            workerId,
            "Worker",
            JsonContent.Create(new { attachmentIds = new[] { Guid.CreateVersion7() } })));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task SubmitCompletion_WholeCrew_UsesForemanAsLead()
    {
        var foremanId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();
        var workOrderId = await SeedWholeCrewAssignmentAsync(foremanId, workerId, started: true);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            foremanId,
            "Foreman",
            JsonContent.Create(new { attachmentIds = new[] { Guid.CreateVersion7() } })));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var envelope = await GetSingleEventAsync<WorkCompletionSubmittedV1>(workOrderId);
        Assert.Equal(foremanId, envelope.Payload.LeadWorkerId);
    }

    [Fact]
    public async Task SubmitCompletion_RepeatedSameRequest_IsIdempotent()
    {
        var actorId = Guid.CreateVersion7();
        var workOrderId = await SeedWorkerAssignmentAsync(actorId, started: true);
        var body = new { attachmentIds = new[] { Guid.CreateVersion7() }, note = "Готово" };

        var first = await _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            actorId,
            "Worker",
            JsonContent.Create(body)));
        var second = await _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            actorId,
            "Worker",
            JsonContent.Create(body)));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Single(await GetOutboxAsync(workOrderId));
        Assert.Single((await LoadWorkOrderAsync(workOrderId)).Completions);
    }

    [Fact]
    public async Task SubmitCompletion_DifferentReportWhileReview_ReturnsConflict()
    {
        var actorId = Guid.CreateVersion7();
        var workOrderId = await SeedWorkerAssignmentAsync(actorId, started: true);

        var first = await _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            actorId,
            "Worker",
            JsonContent.Create(new { attachmentIds = new[] { Guid.CreateVersion7() }, note = "Первый" })));
        var second = await _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            actorId,
            "Worker",
            JsonContent.Create(new { attachmentIds = new[] { Guid.CreateVersion7() }, note = "Второй" })));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Single(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task SubmitCompletion_ConcurrentSameRequest_CreateSingleEvent()
    {
        var actorId = Guid.CreateVersion7();
        var workOrderId = await SeedWorkerAssignmentAsync(actorId, started: true);
        var body = new { attachmentIds = new[] { Guid.CreateVersion7() }, note = "Готово" };

        var first = _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            actorId,
            "Worker",
            JsonContent.Create(body)));
        var second = _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            actorId,
            "Worker",
            JsonContent.Create(body)));

        var responses = await Task.WhenAll(first, second);

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Single(await GetOutboxAsync(workOrderId));
        Assert.Single((await LoadWorkOrderAsync(workOrderId)).Completions);
    }

    [Fact]
    public async Task SubmitCompletion_ConcurrentDifferentRequests_OneConflicts()
    {
        var actorId = Guid.CreateVersion7();
        var workOrderId = await SeedWorkerAssignmentAsync(actorId, started: true);

        var first = _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            actorId,
            "Worker",
            JsonContent.Create(new { attachmentIds = new[] { Guid.CreateVersion7() }, note = "Первый" })));
        var second = _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            actorId,
            "Worker",
            JsonContent.Create(new { attachmentIds = new[] { Guid.CreateVersion7() }, note = "Второй" })));

        var responses = await Task.WhenAll(first, second);

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Single(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task SubmitCompletion_BeforeStart_ReturnsConflict()
    {
        var actorId = Guid.CreateVersion7();
        var workOrderId = await SeedWorkerAssignmentAsync(actorId, started: false);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            actorId,
            "Worker",
            JsonContent.Create(new { attachmentIds = new[] { Guid.CreateVersion7() } })));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task SubmitCompletion_InvalidAttachmentsAndTooMany_AreRejected()
    {
        var actorId = Guid.CreateVersion7();
        var workOrderId = await SeedWorkerAssignmentAsync(actorId, started: true);
        var duplicate = Guid.CreateVersion7();

        var duplicateResponse = await _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            actorId,
            "Worker",
            JsonContent.Create(new { attachmentIds = new[] { duplicate, duplicate } })));
        var tooManyResponse = await _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            actorId,
            "Worker",
            JsonContent.Create(new
            {
                attachmentIds = Enumerable.Range(0, 21).Select(_ => Guid.CreateVersion7()).ToArray(),
            })));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, duplicateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooManyResponse.StatusCode);
        Assert.Empty(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task SubmitCompletion_TooLongNote_ReturnsUnprocessableEntity()
    {
        var actorId = Guid.CreateVersion7();
        var workOrderId = await SeedWorkerAssignmentAsync(actorId, started: true);

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            actorId,
            "Worker",
            JsonContent.Create(new
            {
                attachmentIds = new[] { Guid.CreateVersion7() },
                note = new string('x', WorkCompletion.MaxNoteLength + 1),
            })));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task GetWorkOrder_ReturnsLatestCompletion()
    {
        var actorId = Guid.CreateVersion7();
        var workOrderId = await SeedWorkerAssignmentAsync(actorId, started: true);
        await _client.SendAsync(CreateRequest(
            workOrderId,
            "completions",
            actorId,
            "Worker",
            JsonContent.Create(new { attachmentIds = new[] { Guid.CreateVersion7() }, note = "Готово" })));

        var response = await _client.SendAsync(CreateRequest(
            workOrderId,
            action: null,
            actorId: Guid.CreateVersion7(),
            role: "Dispatcher",
            method: HttpMethod.Get));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<WorkOrderView>();
        Assert.Equal("Готово", body!.Completion!.Note);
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

    private async Task<Guid> SeedWorkerAssignmentAsync(Guid workerId, bool started)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var now = DateTimeOffset.UtcNow;
        var workOrder = CreateAcceptedWorkOrder(now);
        var assignment = WorkOrderAssignment.AssignToWorker(
            workOrder.Id,
            workOrder.ContractorId,
            workerId,
            now.AddSeconds(1));
        workOrder.AssignWorkers(assignment, now.AddSeconds(1));
        if (started)
        {
            workOrder.StartWork(now.AddSeconds(2));
        }

        dbContext.WorkOrders.Add(workOrder);
        dbContext.WorkOrderAssignments.Add(assignment);
        await dbContext.SaveChangesAsync();
        return workOrder.Id;
    }

    private async Task<Guid> SeedTeamAssignmentAsync(Guid leadId, Guid workerId, bool started)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var now = DateTimeOffset.UtcNow;
        var workOrder = CreateAcceptedWorkOrder(now);
        var appointment = WorkOrderAssignment.AssignToTeamMembers(
            workOrder.Id,
            workOrder.ContractorId,
            Guid.CreateVersion7(),
            [leadId, workerId],
            leadId,
            now.AddSeconds(1));
        workOrder.AssignWorkers(appointment, now.AddSeconds(1));
        if (started)
        {
            workOrder.StartWork(now.AddSeconds(2));
        }

        dbContext.WorkOrders.Add(workOrder);
        dbContext.WorkOrderAssignments.Add(appointment);
        await dbContext.SaveChangesAsync();
        return workOrder.Id;
    }

    private async Task<Guid> SeedWholeCrewAssignmentAsync(Guid foremanId, Guid workerId, bool started)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var now = DateTimeOffset.UtcNow;
        var workOrder = CreateAcceptedWorkOrder(now);
        var assignment = WorkOrderAssignment.AssignToWholeCrew(
            workOrder.Id,
            workOrder.ContractorId,
            Guid.CreateVersion7(),
            foremanId,
            [foremanId, workerId],
            now.AddSeconds(1));
        workOrder.AssignWorkers(assignment, now.AddSeconds(1));
        if (started)
        {
            workOrder.StartWork(now.AddSeconds(2));
        }

        dbContext.WorkOrders.Add(workOrder);
        dbContext.WorkOrderAssignments.Add(assignment);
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

    private async Task<WorkOrder> LoadWorkOrderAsync(Guid workOrderId)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        return await dbContext.WorkOrders
            .AsNoTracking()
            .Include(item => item.Assignments)
                .ThenInclude(assignment => assignment.Workers)
            .Include(item => item.Completions)
                .ThenInclude(completion => completion.Attachments)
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
        string? action,
        Guid actorId,
        string role,
        HttpContent? content = null,
        Guid? organizationId = null,
        HttpMethod? method = null)
    {
        var path = action is null
            ? $"/api/v1/work-orders/{workOrderId}"
            : $"/api/v1/work-orders/{workOrderId}/{action}";
        var request = new HttpRequestMessage(method ?? HttpMethod.Post, path)
        {
            Content = content,
        };

        request.Headers.Add(TestAuthHandler.EmployeeIdHeader, actorId.ToString());
        request.Headers.Add(TestAuthHandler.OrganizationIdHeader, (organizationId ?? _contractorId).ToString());
        request.Headers.Add(TestAuthHandler.RolesHeader, role);

        return request;
    }
}
