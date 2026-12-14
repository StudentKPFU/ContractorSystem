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
/// Проверяет JWT-аутентификацию, <c>organizationId</c> и чтение карточки наряда.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class WorkOrderApiTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly Guid _contractorId = Guid.CreateVersion7();
    private DispatchApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_api_{Guid.CreateVersion7():N}",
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
    public async Task Get_WithoutAuthentication_ReturnsUnauthorized()
    {
        var workOrderId = await SeedWorkOrderAsync();

        var response = await _client.GetAsync($"/api/v1/work-orders/{workOrderId}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_AsWorker_ReturnsForbidden()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var request = CreateRequest(workOrderId, actorId: Guid.CreateVersion7(), _contractorId, "Worker");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Get_WithoutOrganization_ReturnsForbidden()
    {
        var workOrderId = await SeedWorkOrderAsync();
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/v1/work-orders/{workOrderId}");
        request.Headers.Add(TestAuthHandler.EmployeeIdHeader, Guid.CreateVersion7().ToString());
        request.Headers.Add(TestAuthHandler.RolesHeader, "Dispatcher");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Get_ForeignOrganization_ReturnsForbidden()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var request = CreateRequest(workOrderId, actorId: Guid.CreateVersion7(), Guid.CreateVersion7(), "Dispatcher");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Get_UnknownWorkOrder_ReturnsNotFound()
    {
        var request = CreateRequest(Guid.CreateVersion7(), Guid.CreateVersion7(), _contractorId, "Dispatcher");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_OwnWorkOrder_ReturnsCardWithSlaInterval()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var request = CreateRequest(workOrderId, actorId: Guid.CreateVersion7(), _contractorId, "Dispatcher");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<WorkOrderView>();

        Assert.NotNull(body);
        Assert.Equal(workOrderId, body.Id);
        Assert.Equal("Assigned", body.Status);
        Assert.Equal("PERM", body.CityCode);
        Assert.NotNull(body.SlaInterval);
        Assert.Equal(1, body.SlaInterval.IntervalIndex);
        Assert.Equal("Normal", body.SlaInterval.Priority);
        Assert.Null(body.SlaInterval.StopReason);
        Assert.Null(body.SlaInterval.StoppedAt);
    }

    [Fact]
    public async Task Accept_TransitionsToAcceptedAndPublishesEvent()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var actorId = Guid.CreateVersion7();
        var request = CreateRequest(
            workOrderId,
            actorId,
            _contractorId,
            "Dispatcher",
            HttpMethod.Post,
            action: "/accept");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<WorkOrderView>();

        Assert.NotNull(body);
        Assert.Equal("Accepted", body.Status);
        Assert.Equal(actorId, body.AcceptedBy);
        Assert.NotNull(body.AcceptedAt);
        Assert.NotNull(body.SlaInterval);
        Assert.Null(body.SlaInterval.StopReason);
        Assert.Null(body.SlaInterval.StoppedAt);

        var stored = await LoadWorkOrderAsync(workOrderId);

        Assert.Equal(WorkOrderStatus.Accepted, stored.Status);
        Assert.Equal(actorId, stored.AcceptedBy);
        Assert.Equal(1, stored.Version);
        Assert.NotNull(stored.ActiveSlaInterval);

        var outbox = Assert.Single(await GetOutboxAsync(workOrderId));
        var envelope = EventSerializer.Deserialize<EventEnvelope<WorkOrderAcceptedV1>>(outbox.Payload);

        Assert.Equal(EventTypeNames.WorkOrderAccepted, envelope.EventType);
        Assert.Equal(workOrderId, envelope.Payload.WorkOrderId);
        Assert.Equal(_contractorId, envelope.Payload.ContractorId);
        Assert.Equal(actorId, envelope.Payload.AcceptedBy);
        Assert.Equal(actorId, envelope.ActorId);
        Assert.Equal("Dispatcher", envelope.ActorRole);
    }

    [Fact]
    public async Task Accept_Twice_ReturnsSameStateWithoutSecondEvent()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var actorId = Guid.CreateVersion7();

        var first = await _client.SendAsync(
            CreateRequest(workOrderId, actorId, _contractorId, "Dispatcher", HttpMethod.Post, action: "/accept"));
        var second = await _client.SendAsync(
            CreateRequest(workOrderId, actorId, _contractorId, "Dispatcher", HttpMethod.Post, action: "/accept"));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Single(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task Reject_TransitionsToManualReviewStopsSlaAndPublishesEvent()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var actorId = Guid.CreateVersion7();
        var request = CreateRequest(
            workOrderId,
            actorId,
            _contractorId,
            "Dispatcher",
            HttpMethod.Post,
            JsonContent.Create(new { reason = "Не наш профиль." }),
            "/reject");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<WorkOrderView>();

        Assert.NotNull(body);
        Assert.Equal("ManualReview", body.Status);
        Assert.Equal(actorId, body.RejectedBy);
        Assert.Equal("Не наш профиль.", body.RejectionReason);
        Assert.NotNull(body.SlaInterval);
        Assert.Equal("ManualReview", body.SlaInterval.StopReason);
        Assert.NotNull(body.SlaInterval.StoppedAt);

        var stored = await LoadWorkOrderAsync(workOrderId);

        Assert.Equal(WorkOrderStatus.ManualReview, stored.Status);
        Assert.Equal(actorId, stored.RejectedBy);
        Assert.Equal("Не наш профиль.", stored.RejectionReason);
        Assert.Equal(1, stored.Version);
        var interval = Assert.Single(stored.SlaIntervals);
        Assert.False(interval.IsActive);
        Assert.Equal(SlaStopReason.ManualReview, interval.StopReason);

        var outbox = Assert.Single(await GetOutboxAsync(workOrderId));
        var envelope = EventSerializer.Deserialize<EventEnvelope<WorkOrderRejectedByContractorV1>>(outbox.Payload);

        Assert.Equal(EventTypeNames.WorkOrderRejectedByContractor, envelope.EventType);
        Assert.Equal(workOrderId, envelope.Payload.WorkOrderId);
        Assert.Equal(actorId, envelope.Payload.RejectedBy);
        Assert.Equal("Не наш профиль.", envelope.Payload.Reason);
        Assert.Equal(actorId, envelope.ActorId);
    }

    [Fact]
    public async Task Reject_Twice_ReturnsSameStateWithoutSecondEvent()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var actorId = Guid.CreateVersion7();
        var first = CreateRequest(
            workOrderId,
            actorId,
            _contractorId,
            "Dispatcher",
            HttpMethod.Post,
            JsonContent.Create(new { reason = "Не наш профиль." }),
            "/reject");
        var second = CreateRequest(
            workOrderId,
            actorId,
            _contractorId,
            "Dispatcher",
            HttpMethod.Post,
            JsonContent.Create(new { reason = "Другая причина." }),
            "/reject");

        var firstResponse = await _client.SendAsync(first);
        var secondResponse = await _client.SendAsync(second);

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        Assert.Single(await GetOutboxAsync(workOrderId));

        var stored = await LoadWorkOrderAsync(workOrderId);

        Assert.Equal("Не наш профиль.", stored.RejectionReason);
    }

    [Fact]
    public async Task Accept_AfterReject_ReturnsConflict()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var actorId = Guid.CreateVersion7();

        var rejectResponse = await _client.SendAsync(
            CreateRequest(
                workOrderId,
                actorId,
                _contractorId,
                "Dispatcher",
                HttpMethod.Post,
                JsonContent.Create(new { reason = "Не наш профиль." }),
                "/reject"));
        var acceptResponse = await _client.SendAsync(
            CreateRequest(workOrderId, actorId, _contractorId, "Dispatcher", HttpMethod.Post, action: "/accept"));

        Assert.Equal(HttpStatusCode.OK, rejectResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, acceptResponse.StatusCode);
        Assert.Single(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task Reject_AfterAccept_ReturnsConflict()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var actorId = Guid.CreateVersion7();

        var acceptResponse = await _client.SendAsync(
            CreateRequest(workOrderId, actorId, _contractorId, "Dispatcher", HttpMethod.Post, action: "/accept"));
        var rejectResponse = await _client.SendAsync(
            CreateRequest(
                workOrderId,
                actorId,
                _contractorId,
                "Dispatcher",
                HttpMethod.Post,
                JsonContent.Create(new { reason = "Не наш профиль." }),
                "/reject"));

        Assert.Equal(HttpStatusCode.OK, acceptResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, rejectResponse.StatusCode);
        Assert.Single(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task Reject_WithEmptyReason_ReturnsBadRequest()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var request = CreateRequest(
            workOrderId,
            Guid.CreateVersion7(),
            _contractorId,
            "Dispatcher",
            HttpMethod.Post,
            JsonContent.Create(new { reason = " " }),
            "/reject");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await GetOutboxAsync(workOrderId));
    }

    [Fact]
    public async Task Accept_ForeignOrganization_ReturnsForbidden()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var request = CreateRequest(
            workOrderId,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "Dispatcher",
            HttpMethod.Post,
            action: "/accept");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Accept_ConcurrentRequests_CreateSingleEvent()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var actorId = Guid.CreateVersion7();

        var first = _client.SendAsync(
            CreateRequest(workOrderId, actorId, _contractorId, "Dispatcher", HttpMethod.Post, action: "/accept"));
        var second = _client.SendAsync(
            CreateRequest(workOrderId, actorId, _contractorId, "Dispatcher", HttpMethod.Post, action: "/accept"));

        var responses = await Task.WhenAll(first, second);

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Single(await GetOutboxAsync(workOrderId));
    }

    private async Task<Guid> SeedWorkOrderAsync()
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

        dbContext.WorkOrders.Add(workOrder);
        await dbContext.SaveChangesAsync();

        return workOrder.Id;
    }

    private async Task<WorkOrder> LoadWorkOrderAsync(Guid workOrderId)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();

        return await dbContext.WorkOrders
            .AsNoTracking()
            .Include(item => item.SlaIntervals)
            .SingleAsync(item => item.Id == workOrderId);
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

    private static HttpRequestMessage CreateRequest(
        Guid workOrderId,
        Guid actorId,
        Guid organizationId,
        string role,
        HttpMethod? method = null,
        HttpContent? content = null,
        string? action = null)
    {
        var request = new HttpRequestMessage(
            method ?? HttpMethod.Get,
            $"/api/v1/work-orders/{workOrderId}{action}")
        {
            Content = content,
        };

        request.Headers.Add(TestAuthHandler.EmployeeIdHeader, actorId.ToString());
        request.Headers.Add(TestAuthHandler.OrganizationIdHeader, organizationId.ToString());
        request.Headers.Add(TestAuthHandler.RolesHeader, role);

        return request;
    }
}
