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
/// Проверяет W-10: принятие и отклонение отчёта, закрытие наряда и события.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class WorkOrderReviewApiTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly Guid _contractorId = Guid.CreateVersion7();
    private DispatchApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_review_{Guid.CreateVersion7():N}",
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
    public async Task AcceptCompletion_ClosesWorkOrderPublishesEventAndCompletesAssignment()
    {
        var reviewerId = Guid.CreateVersion7();
        var seed = await SeedCompletionAsync();

        var response = await SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/accept",
            reviewerId,
            "Dispatcher");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<WorkOrderCompletionResult>();
        Assert.Equal("Closed", body!.WorkOrderStatus);
        Assert.Equal("Resolved", body.CloseReason);
        Assert.NotNull(body.ClosedAt);
        Assert.Equal("Accepted", body.CompletionStatus);
        Assert.Equal(reviewerId, body.ReviewedBy);

        var stored = await LoadWorkOrderAsync(seed.WorkOrderId);
        Assert.Equal(WorkOrderStatus.Closed, stored.Status);
        Assert.Equal(WorkOrderCloseReason.Resolved, stored.CloseReason);
        Assert.Equal(SlaStopReason.Resolved, stored.SlaIntervals.Single().StopReason);
        Assert.Equal(WorkOrderAssignmentStatus.Completed, Assert.Single(stored.Assignments).Status);
        Assert.Same(stored.Assignments.Single(), stored.CurrentAssignment);

        var envelope = await GetSingleEventAsync<WorkOrderClosedV1>(seed.WorkOrderId);
        Assert.Equal(seed.WorkOrderId, envelope.Payload.WorkOrderId);
        Assert.Equal(seed.PrimaryIncidentId, envelope.Payload.IncidentId);
        Assert.Equal([seed.PrimaryIncidentId], envelope.Payload.IncidentIds);
        Assert.Equal("Resolved", envelope.Payload.CloseReason);
        Assert.Equal(reviewerId, envelope.Payload.ClosedBy);
        Assert.Equal(seed.CompletionId, envelope.Payload.CompletionId);
        Assert.Equal(seed.AttachmentIds.OrderBy(id => id), envelope.Payload.AttachmentIds.OrderBy(id => id));
        Assert.Equal("Dispatcher", envelope.ActorRole);
        Assert.Equal(reviewerId, envelope.ActorId);
    }

    [Fact]
    public async Task AcceptCompletion_IncludesAllLinkedDuplicateIncidents()
    {
        var seed = await SeedCompletionAsync(withDuplicateIncident: true);

        var response = await SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/accept",
            Guid.CreateVersion7(),
            "Dispatcher");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var envelope = await GetSingleEventAsync<WorkOrderClosedV1>(seed.WorkOrderId);
        Assert.Equal(2, envelope.Payload.IncidentIds.Count);
        Assert.Contains(seed.PrimaryIncidentId, envelope.Payload.IncidentIds);
        Assert.Contains(seed.DuplicateIncidentId!.Value, envelope.Payload.IncidentIds);
    }

    [Fact]
    public async Task RejectCompletion_ReturnsToWorkAndPublishesRejectedEvent()
    {
        var reviewerId = Guid.CreateVersion7();
        var seed = await SeedCompletionAsync();

        var response = await SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/reject",
            reviewerId,
            "Dispatcher",
            JsonContent.Create(new { comment = "  Не приложен акт  " }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<WorkOrderCompletionResult>();
        Assert.Equal("InProgress", body!.WorkOrderStatus);
        Assert.Equal("Rejected", body.CompletionStatus);
        Assert.Equal("Не приложен акт", body.RejectionComment);
        Assert.Equal(reviewerId, body.ReviewedBy);

        var stored = await LoadWorkOrderAsync(seed.WorkOrderId);
        Assert.Equal(WorkOrderStatus.InProgress, stored.Status);
        Assert.NotNull(stored.ActiveSlaInterval);
        Assert.Equal(WorkOrderAssignmentStatus.Assigned, Assert.Single(stored.Assignments).Status);

        var envelope = await GetSingleEventAsync<WorkCompletionRejectedV1>(seed.WorkOrderId);
        Assert.Equal(seed.WorkOrderId, envelope.Payload.WorkOrderId);
        Assert.Equal(reviewerId, envelope.Payload.ReviewedBy);
        Assert.Equal("Не приложен акт", envelope.Payload.Comments);
        Assert.Equal("Dispatcher", envelope.ActorRole);
        Assert.Single(await GetOutboxAsync(seed.WorkOrderId));
    }

    [Fact]
    public async Task AcceptCompletion_Repeated_IsIdempotent()
    {
        var seed = await SeedCompletionAsync();

        var first = await SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/accept",
            Guid.CreateVersion7(),
            "Dispatcher");
        var second = await SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/accept",
            Guid.CreateVersion7(),
            "Dispatcher");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Single(await GetOutboxAsync(seed.WorkOrderId));
    }

    [Fact]
    public async Task AcceptCompletion_WaitsForDuplicateDecisionLock()
    {
        var seed = await SeedCompletionAsync();
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var categoryLock = scope.ServiceProvider.GetRequiredService<IWorkOrderCategoryLock>();
        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        await categoryLock.AcquireAsync("WATER");

        var acceptTask = SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/accept",
            Guid.CreateVersion7(),
            "Dispatcher");

        await Task.Delay(TimeSpan.FromMilliseconds(300));
        Assert.False(acceptTask.IsCompleted);

        await transaction.CommitAsync();
        var response = await acceptTask.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task RejectCompletion_Repeated_IsIdempotent()
    {
        var seed = await SeedCompletionAsync();
        var content = new { comment = "Не приложен акт" };

        var first = await SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/reject",
            Guid.CreateVersion7(),
            "Dispatcher",
            JsonContent.Create(content));
        var second = await SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/reject",
            Guid.CreateVersion7(),
            "Dispatcher",
            JsonContent.Create(content));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Single(await GetOutboxAsync(seed.WorkOrderId));
    }

    [Fact]
    public async Task RejectThenAccept_ReturnsConflict()
    {
        var seed = await SeedCompletionAsync();
        var rejected = await SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/reject",
            Guid.CreateVersion7(),
            "Dispatcher",
            JsonContent.Create(new { comment = "Не приложен акт" }));
        var accepted = await SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/accept",
            Guid.CreateVersion7(),
            "Dispatcher");

        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, accepted.StatusCode);
        var envelope = await GetSingleEventAsync<WorkCompletionRejectedV1>(seed.WorkOrderId);
        Assert.Equal(EventTypeNames.WorkCompletionRejected, envelope.EventType);
        Assert.Single(await GetOutboxAsync(seed.WorkOrderId));
    }

    [Fact]
    public async Task AcceptThenReject_ReturnsConflict()
    {
        var seed = await SeedCompletionAsync();
        var accepted = await SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/accept",
            Guid.CreateVersion7(),
            "Dispatcher");
        var rejected = await SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/reject",
            Guid.CreateVersion7(),
            "Dispatcher",
            JsonContent.Create(new { comment = "Не приложен акт" }));

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.Single(await GetOutboxAsync(seed.WorkOrderId));
    }

    [Fact]
    public async Task RejectCompletion_EmptyComment_ReturnsBadRequest()
    {
        var seed = await SeedCompletionAsync();

        var response = await SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/reject",
            Guid.CreateVersion7(),
            "Dispatcher",
            JsonContent.Create(new { comment = "   " }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await GetOutboxAsync(seed.WorkOrderId));
        Assert.Equal(WorkOrderStatus.CompletionReview, (await LoadWorkOrderAsync(seed.WorkOrderId)).Status);
    }

    [Fact]
    public async Task AcceptCompletion_MissingReport_ReturnsNotFound()
    {
        var seed = await SeedCompletionAsync();

        var response = await SendAsync(
            seed.WorkOrderId,
            $"completions/{Guid.CreateVersion7()}/accept",
            Guid.CreateVersion7(),
            "Dispatcher");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await GetOutboxAsync(seed.WorkOrderId));
    }

    [Fact]
    public async Task AcceptCompletion_ForeignOrganization_ReturnsForbidden()
    {
        var seed = await SeedCompletionAsync();

        var response = await SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/accept",
            Guid.CreateVersion7(),
            "Dispatcher",
            organizationId: Guid.CreateVersion7());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(await GetOutboxAsync(seed.WorkOrderId));
    }

    [Fact]
    public async Task ConcurrentAcceptAndReject_OneWinsOtherConflicts()
    {
        var seed = await SeedCompletionAsync();

        var accept = SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/accept",
            Guid.CreateVersion7(),
            "Dispatcher");
        var reject = SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/reject",
            Guid.CreateVersion7(),
            "Dispatcher",
            JsonContent.Create(new { comment = "Не приложен акт" }));

        var responses = await Task.WhenAll(accept, reject);

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Single(await GetOutboxAsync(seed.WorkOrderId));
    }

    [Fact]
    public async Task ConcurrentAccept_OnlyOneEvent()
    {
        var seed = await SeedCompletionAsync();

        var first = SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/accept",
            Guid.CreateVersion7(),
            "Dispatcher");
        var second = SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/accept",
            Guid.CreateVersion7(),
            "Dispatcher");

        var responses = await Task.WhenAll(first, second);

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Single(await GetOutboxAsync(seed.WorkOrderId));
        Assert.Equal(WorkOrderStatus.Closed, (await LoadWorkOrderAsync(seed.WorkOrderId)).Status);
    }

    [Fact]
    public async Task AcceptCompletion_AfterRejectNewReport_ClosesNewReport()
    {
        var seed = await SeedCompletionAsync();
        var rejected = await SendAsync(
            seed.WorkOrderId,
            $"completions/{seed.CompletionId}/reject",
            Guid.CreateVersion7(),
            "Dispatcher",
            JsonContent.Create(new { comment = "Нужен акт" }));
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);

        var submitted = await SendAsync(
            seed.WorkOrderId,
            "completions",
            seed.WorkerId,
            "Worker",
            JsonContent.Create(new { attachmentIds = new[] { Guid.CreateVersion7() }, note = "Акт приложен" }));
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        var submittedBody = await submitted.Content.ReadFromJsonAsync<WorkOrderCompletionResult>();
        var newCompletionId = submittedBody!.CompletionId;

        var accepted = await SendAsync(
            seed.WorkOrderId,
            $"completions/{newCompletionId}/accept",
            Guid.CreateVersion7(),
            "Dispatcher");

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var body = await accepted.Content.ReadFromJsonAsync<WorkOrderCompletionResult>();
        Assert.Equal("Closed", body!.WorkOrderStatus);
        Assert.Equal("Accepted", body.CompletionStatus);
        Assert.Equal(newCompletionId, body.CompletionId);
        Assert.Equal(2, (await LoadWorkOrderAsync(seed.WorkOrderId)).Completions.Count);
    }

    private async Task<SeedResult> SeedCompletionAsync(bool withDuplicateIncident = false)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var now = DateTimeOffset.UtcNow.AddMinutes(-5);
        var workOrder = CreateAcceptedWorkOrder(now);
        var workerId = Guid.CreateVersion7();
        var assignment = WorkOrderAssignment.AssignToWorker(
            workOrder.Id,
            workOrder.ContractorId,
            workerId,
            now.AddSeconds(1));
        workOrder.AssignWorkers(assignment, now.AddSeconds(1));
        workOrder.StartWork(now.AddSeconds(2));

        var attachmentIds = new[] { Guid.CreateVersion7(), Guid.CreateVersion7() };
        var completion = WorkCompletion.Submit(
            workOrder.Id,
            workerId,
            leadWorkerId: null,
            note: "Готово",
            attachmentIds: attachmentIds,
            submittedAt: now.AddSeconds(3));
        workOrder.SubmitCompletion(completion, now.AddSeconds(3));

        var primaryLink = WorkOrderIncident.LinkPrimary(
            workOrder.Id,
            workOrder.PrimaryIncidentId,
            workOrder.CategoryCode,
            workOrder.Latitude,
            workOrder.Longitude,
            workOrder.AssetId,
            now,
            now);

        dbContext.WorkOrders.Add(workOrder);
        dbContext.WorkOrderAssignments.Add(assignment);
        dbContext.WorkOrderIncidents.Add(primaryLink);
        await dbContext.SaveChangesAsync();

        Guid? duplicateIncidentId = null;
        if (withDuplicateIncident)
        {
            duplicateIncidentId = Guid.CreateVersion7();
            await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO work_order_incident
                    (work_order_id, incident_id, incident_category, incident_latitude,
                     incident_longitude, incident_asset_id, incident_registered_at,
                     link_type, linked_by, link_reason, linked_at)
                VALUES
                    ({workOrder.Id}, {duplicateIncidentId.Value}, {workOrder.CategoryCode},
                     {workOrder.Latitude}, {workOrder.Longitude}, NULL, {now},
                     'Duplicate', 'Dispatcher', 'Проверка дубликата', {now})
                """);
        }

        return new SeedResult(
            workOrder.Id,
            completion.Id,
            workerId,
            workOrder.PrimaryIncidentId,
            duplicateIncidentId,
            attachmentIds);
    }

    private async Task<WorkOrder> LoadWorkOrderAsync(Guid workOrderId)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        return await dbContext.WorkOrders
            .AsNoTracking()
            .Include(item => item.SlaIntervals)
            .Include(item => item.Assignments)
                .ThenInclude(assignment => assignment.Workers)
            .Include(item => item.Completions)
                .ThenInclude(completion => completion.Attachments)
            .SingleAsync(item => item.Id == workOrderId);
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

    private async Task<HttpResponseMessage> SendAsync(
        Guid workOrderId,
        string action,
        Guid actorId,
        string role,
        HttpContent? content = null,
        Guid? organizationId = null)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/work-orders/{workOrderId}/{action}")
        {
            Content = content,
        };
        request.Headers.Add(TestAuthHandler.EmployeeIdHeader, actorId.ToString());
        request.Headers.Add(
            TestAuthHandler.OrganizationIdHeader,
            (organizationId ?? _contractorId).ToString());
        request.Headers.Add(TestAuthHandler.RolesHeader, role);
        return await _client.SendAsync(request);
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

    private sealed record SeedResult(
        Guid WorkOrderId,
        Guid CompletionId,
        Guid WorkerId,
        Guid PrimaryIncidentId,
        Guid? DuplicateIncidentId,
        IReadOnlyList<Guid> AttachmentIds);
}
