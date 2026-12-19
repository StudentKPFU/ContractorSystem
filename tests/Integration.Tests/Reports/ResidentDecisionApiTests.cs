using System.Net;
using System.Net.Http.Json;
using Contracts.Events;
using Contracts.Events.Incident;
using IncidentService.Application.Incidents;
using IncidentService.Domain.Incidents;
using IncidentService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integration.Tests.Reports;

/// <summary>Проверяет C-03, C-04 и права жителя на решения по окну.</summary>
[Collection(IncidentCollection.Name)]
public sealed class ResidentDecisionApiTests(PostgresFixture postgres) : IAsyncLifetime
{
    private IncidentApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _factory = new IncidentApiFactory(
            postgres.ConnectionString,
            kafkaBootstrapServers: "localhost:1",
            startBackgroundServices: false);
        _client = _factory.CreateClient();
        await _factory.ResetDatabaseAsync();
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Confirm_ClosesIncidentAndQueuesOnlyIncidentClosed()
    {
        var seed = await SeedAsync();

        var response = await PostAsync(seed.IncidentId, "confirm", seed.ResidentId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ResidentDecisionResult>();
        Assert.NotNull(body);
        Assert.Equal("Closed", body.Status);
        Assert.Equal("ResidentConfirmed", body.CloseReason);
        Assert.Equal("Confirmed", body.CurrentWindow.Status);

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();
        var incident = await dbContext.Incidents.AsNoTracking().SingleAsync(item => item.Id == seed.IncidentId);
        var window = await dbContext.ComplaintWindows.AsNoTracking().SingleAsync(item => item.IncidentId == seed.IncidentId);
        var decision = await dbContext.ResidentDecisions.AsNoTracking().SingleAsync(item => item.IncidentId == seed.IncidentId);

        Assert.Equal(IncidentStatus.Closed, incident.Status);
        Assert.Equal(IncidentCloseReason.ResidentConfirmed, incident.CloseReason);
        Assert.Equal(incident.ClosedAt, window.ClosedAt);
        Assert.Equal(ComplaintWindowStatus.Confirmed, window.Status);
        Assert.Equal(ResidentDecisionType.Confirmed, decision.Decision);
        Assert.Null(decision.Comment);
        Assert.Equal(seed.ResidentId, decision.ResidentId);

        var message = Assert.Single(await dbContext.Outbox.AsNoTracking().ToListAsync());
        Assert.Equal(EventTypeNames.IncidentClosed, message.EventType);
        var envelope = EventSerializer.Deserialize<EventEnvelope<IncidentClosedV1>>(message.Payload);
        Assert.Equal(seed.IncidentId, envelope.Payload.IncidentId);
        Assert.Equal("ResidentConfirmed", envelope.Payload.CloseReason);
        Assert.Equal(seed.ResidentId, envelope.Payload.ClosedBy);
        Assert.Equal(incident.ClosedAt, envelope.Payload.ClosedAt);
        Assert.Equal(seed.ResidentId, envelope.ActorId);
        Assert.Equal("Resident", envelope.ActorRole);
    }

    [Fact]
    public async Task Reject_RecordsDecisionAndQueuesComplaintWithSourceWorkOrder()
    {
        var seed = await SeedAsync();

        var response = await PostAsync(
            seed.IncidentId,
            "reject",
            seed.ResidentId,
            JsonContent.Create(new { comment = "  Осталась течь под раковиной  " }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ResidentDecisionResult>();
        Assert.NotNull(body);
        Assert.Equal("InProgress", body.Status);
        Assert.Null(body.CloseReason);
        Assert.Equal("Rejected", body.CurrentWindow.Status);

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();
        var incident = await dbContext.Incidents.AsNoTracking().SingleAsync(item => item.Id == seed.IncidentId);
        var window = await dbContext.ComplaintWindows.AsNoTracking().SingleAsync(item => item.IncidentId == seed.IncidentId);
        var decision = await dbContext.ResidentDecisions.AsNoTracking().SingleAsync(item => item.IncidentId == seed.IncidentId);

        Assert.Equal(IncidentStatus.InProgress, incident.Status);
        Assert.Null(incident.CloseReason);
        Assert.Equal(ComplaintWindowStatus.Rejected, window.Status);
        Assert.Equal(ResidentDecisionType.Rejected, decision.Decision);
        Assert.Equal("Осталась течь под раковиной", decision.Comment);

        var message = Assert.Single(await dbContext.Outbox.AsNoTracking().ToListAsync());
        Assert.Equal(EventTypeNames.ResidentDecisionReceived, message.EventType);
        var envelope = EventSerializer.Deserialize<EventEnvelope<ResidentDecisionReceivedV1>>(message.Payload);
        Assert.Equal(seed.IncidentId, envelope.Payload.IncidentId);
        Assert.Equal(seed.SourceWorkOrderId, envelope.Payload.SourceWorkOrderId);
        Assert.Equal(seed.ResidentId, envelope.Payload.ResidentId);
        Assert.Equal("Rejected", envelope.Payload.Decision);
        Assert.Equal("Осталась течь под раковиной", envelope.Payload.Comment);
        Assert.Equal(seed.ResidentId, envelope.ActorId);
        Assert.Equal("Resident", envelope.ActorRole);
    }

    [Fact]
    public async Task Confirm_Repeated_IsIdempotentAndCannotBeChangedToReject()
    {
        var seed = await SeedAsync();

        Assert.Equal(HttpStatusCode.OK, (await PostAsync(seed.IncidentId, "confirm", seed.ResidentId)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(seed.IncidentId, "confirm", seed.ResidentId)).StatusCode);
        var rejected = await PostAsync(
            seed.IncidentId,
            "reject",
            seed.ResidentId,
            JsonContent.Create(new { comment = "Передумал" }));

        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();
        Assert.Single(await dbContext.ResidentDecisions.ToListAsync());
        Assert.Equal(EventTypeNames.IncidentClosed, (await dbContext.Outbox.SingleAsync()).EventType);
    }

    [Fact]
    public async Task Reject_WithoutComment_ReturnsBadRequestAndDoesNotCloseWindow()
    {
        var seed = await SeedAsync();

        var response = await PostAsync(
            seed.IncidentId,
            "reject",
            seed.ResidentId,
            JsonContent.Create(new { comment = "   " }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();
        Assert.Equal(ComplaintWindowStatus.Open, (await dbContext.ComplaintWindows.SingleAsync()).Status);
        Assert.Equal(IncidentStatus.AwaitingResident, (await dbContext.Incidents.SingleAsync()).Status);
        Assert.Empty(await dbContext.ResidentDecisions.ToListAsync());
        Assert.Empty(await dbContext.Outbox.ToListAsync());
    }

    [Fact]
    public async Task Decision_ByAnotherResident_ReturnsNotFound()
    {
        var seed = await SeedAsync();

        var confirm = await PostAsync(seed.IncidentId, "confirm", Guid.CreateVersion7());
        var reject = await PostAsync(
            seed.IncidentId,
            "reject",
            Guid.CreateVersion7(),
            JsonContent.Create(new { comment = "Чужая претензия" }));

        Assert.Equal(HttpStatusCode.NotFound, confirm.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, reject.StatusCode);
    }

    [Fact]
    public async Task Decision_AfterExpiry_ReturnsConflict()
    {
        var now = DateTimeOffset.UtcNow;
        var seed = await IncidentClosureSeed.AwaitingAsync(
            _factory,
            Guid.CreateVersion7(),
            now.AddDays(-8));

        var response = await PostAsync(seed.IncidentId, "confirm", seed.ResidentId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    private async Task<IncidentSeed> SeedAsync()
    {
        var now = DateTimeOffset.UtcNow;
        return await IncidentClosureSeed.AwaitingAsync(
            _factory,
            Guid.CreateVersion7(),
            now.AddDays(-1));
    }

    private async Task<HttpResponseMessage> PostAsync(
        Guid incidentId,
        string action,
        Guid residentId,
        HttpContent? content = null)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/incidents/{incidentId}/{action}")
        {
            Content = content,
        };
        request.Headers.Add(TestAuthHandler.UserHeader, residentId.ToString());
        return await _client.SendAsync(request);
    }
}
