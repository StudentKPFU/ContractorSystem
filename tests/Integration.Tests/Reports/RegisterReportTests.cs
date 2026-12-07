using System.Net;
using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Messaging.Outbox;
using IncidentService.Domain.Incidents;
using IncidentService.Domain.Reports;
using IncidentService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integration.Tests.Reports;

/// <summary>
/// Проверяет регистрацию обращения: транзакционность, идемпотентность и публикацию события.
/// </summary>
/// <remarks>
/// Каждый тест использует уникальные <c>residentId</c> и <c>Idempotency-Key</c> и очищает
/// таблицы Incident перед стартом: база общая для всей коллекции.
/// </remarks>
[Collection(IncidentCollection.Name)]
public sealed class RegisterReportTests(PostgresFixture postgres) : IAsyncLifetime
{
    private IncidentApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _factory = new IncidentApiFactory(postgres.ConnectionString, kafkaBootstrapServers: "localhost:1", startBackgroundServices: false);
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
    public async Task PostReport_CreatesReportIncidentAndOutbox()
    {
        var residentId = Guid.CreateVersion7();
        var idempotencyKey = Guid.CreateVersion7();
        var attachmentIds = new[] { Guid.CreateVersion7(), Guid.CreateVersion7() };

        var response = await ReportsApi.PostAsync(
            _client,
            residentId,
            idempotencyKey.ToString(),
            ReportsApi.CreateBody(attachmentIds));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await ReportsApi.ReadAsync(response);

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();

        var report = await dbContext.Reports
            .Include(item => item.Attachments)
            .SingleAsync(item => item.Id == body.ReportId);

        var incident = await dbContext.Incidents.SingleAsync(item => item.Id == body.IncidentId);

        Assert.Equal(residentId, report.ResidentId);
        Assert.Equal(idempotencyKey, report.IdempotencyKey);
        Assert.Equal(ReportStatus.Validated, report.Status);
        Assert.NotNull(report.ValidatedAt);
        Assert.Equal(2, report.Attachments.Count);
        Assert.Equal(report.Id, incident.ReportId);
        Assert.Equal(IncidentStatus.Registered, incident.Status);
        Assert.Equal(incident.RegisteredAt, body.RegisteredAt);

        var outbox = await dbContext.Outbox.AsNoTracking().SingleAsync();

        Assert.Equal(AggregateTypes.Incident, outbox.AggregateType);
        Assert.Equal(incident.Id.ToString(), outbox.AggregateId);
        Assert.Equal(EventTypeNames.IncidentCreated, outbox.EventType);
        Assert.Equal(1, outbox.EventVersion);
        Assert.Null(outbox.PublishedAt);

        var envelope = EventSerializer.Deserialize<EventEnvelope<IncidentCreatedV1>>(outbox.Payload);

        Assert.Equal(incident.Id, envelope.Payload.IncidentId);
        Assert.Equal(report.Id, envelope.Payload.ReportId);
        Assert.Equal(residentId, envelope.Payload.ResidentId);
        Assert.Equal(incident.RegisteredAt, envelope.OccurredAt);
        Assert.Equal(attachmentIds, envelope.Payload.AttachmentIds);
    }

    [Fact]
    public async Task PostReport_SameIdempotencyKey_ReturnsExistingWithoutSecondEvent()
    {
        var residentId = Guid.CreateVersion7();
        var idempotencyKey = Guid.CreateVersion7().ToString();

        var first = await ReportsApi.PostAsync(
            _client,
            residentId,
            idempotencyKey,
            ReportsApi.CreateBody());

        var second = await ReportsApi.PostAsync(
            _client,
            residentId,
            idempotencyKey,
            ReportsApi.CreateBody());

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var firstBody = await ReportsApi.ReadAsync(first);
        var secondBody = await ReportsApi.ReadAsync(second);

        Assert.Equal(firstBody.ReportId, secondBody.ReportId);
        Assert.Equal(firstBody.IncidentId, secondBody.IncidentId);

        var counts = await CountAsync();

        Assert.Equal(1, counts.Reports);
        Assert.Equal(1, counts.Incidents);
        Assert.Equal(1, counts.Outbox);
    }

    [Fact]
    public async Task PostReport_SameKeyInParallel_CreatesSingleIncident()
    {
        var residentId = Guid.CreateVersion7();
        var idempotencyKey = Guid.CreateVersion7().ToString();

        var requests = Enumerable.Range(0, 2)
            .Select(_ => ReportsApi.PostAsync(_client, residentId, idempotencyKey, ReportsApi.CreateBody()))
            .ToArray();

        var responses = await Task.WhenAll(requests);

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));

        var bodies = await Task.WhenAll(responses.Select(ReportsApi.ReadAsync).ToArray());

        Assert.Equal(bodies[0].ReportId, bodies[1].ReportId);
        Assert.Equal(bodies[0].IncidentId, bodies[1].IncidentId);

        var counts = await CountAsync();

        Assert.Equal(1, counts.Reports);
        Assert.Equal(1, counts.Incidents);
        Assert.Equal(1, counts.Outbox);
    }

    [Fact]
    public async Task PostReport_MissingIdempotencyKey_ReturnsProblem()
    {
        var response = await ReportsApi.PostAsync(
            _client,
            Guid.CreateVersion7(),
            idempotencyKey: null,
            ReportsApi.CreateBody());

        await ReportsApi.AssertProblemAsync(response, StatusCodes.Status400BadRequest);
    }

    [Fact]
    public async Task PostReport_InvalidIdempotencyKey_ReturnsProblem()
    {
        var response = await ReportsApi.PostAsync(
            _client,
            Guid.CreateVersion7(),
            idempotencyKey: "не-uuid",
            ReportsApi.CreateBody());

        await ReportsApi.AssertProblemAsync(response, StatusCodes.Status400BadRequest);
    }

    [Fact]
    public async Task PostReport_WithoutResident_ReturnsUnauthorized()
    {
        var response = await ReportsApi.PostAsync(
            _client,
            residentId: null,
            Guid.CreateVersion7().ToString(),
            ReportsApi.CreateBody());

        // Отказ выдаёт конвейер аутентификации ([Authorize]), поэтому тела problem+json нет.
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PostReport_InvalidCoordinates_ReturnsValidationProblem()
    {
        var invalid = ReportsApi.CreateBody() with { Latitude = 91 };

        var response = await ReportsApi.PostAsync(
            _client,
            Guid.CreateVersion7(),
            Guid.CreateVersion7().ToString(),
            invalid);

        await ReportsApi.AssertProblemAsync(response, StatusCodes.Status400BadRequest);
    }

    [Fact]
    public async Task PostReport_CorrelationIdFlowsToEnvelopeAndResponse()
    {
        var residentId = Guid.CreateVersion7();
        var correlationId = Guid.CreateVersion7();

        var response = await ReportsApi.PostAsync(
            _client,
            residentId,
            Guid.CreateVersion7().ToString(),
            ReportsApi.CreateBody(),
            correlationId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(correlationId.ToString(), response.Headers.GetValues(ReportsApi.CorrelationHeader).Single());

        var outbox = await ReadSingleOutboxAsync();
        var envelope = EventSerializer.Deserialize<EventEnvelope<IncidentCreatedV1>>(outbox.Payload);

        Assert.Equal(correlationId, envelope.CorrelationId);
        Assert.Equal(residentId, envelope.ActorId);
        Assert.Equal("Resident", envelope.ActorRole);
    }

    private async Task<(int Reports, int Incidents, int Outbox)> CountAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();

        return (
            await dbContext.Reports.CountAsync(),
            await dbContext.Incidents.CountAsync(),
            await dbContext.Outbox.CountAsync());
    }

    private async Task<OutboxMessage> ReadSingleOutboxAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();

        return await dbContext.Outbox.AsNoTracking().SingleAsync();
    }
}
