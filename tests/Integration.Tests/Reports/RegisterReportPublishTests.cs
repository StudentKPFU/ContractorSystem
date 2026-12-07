using System.Net;
using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Messaging.Outbox;
using IncidentService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integration.Tests.Reports;

/// <summary>
/// Проверяет, что зарегистрированное обращение доходит до Kafka событием <c>IncidentCreated</c>.
/// </summary>
/// <remarks>
/// Здесь поднимается настоящий публикатор Outbox: тест проверяет не только запись в таблицу,
/// но и весь путь до топика. Используется отдельный набор с собственными PostgreSQL и Kafka,
/// чтобы сообщения не смешивались с тестами Dispatch.
/// </remarks>
[Collection(IncidentMessagingCollection.Name)]
public sealed class RegisterReportPublishTests(PostgresFixture postgres, KafkaFixture kafka) : IAsyncLifetime
{
    private IncidentApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _factory = new IncidentApiFactory(postgres.ConnectionString, kafka.BootstrapServers, startBackgroundServices: true);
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
    public async Task PostReport_PublishesIncidentCreatedToKafka()
    {
        var residentId = Guid.CreateVersion7();

        var response = await ReportsApi.PostAsync(
            _client,
            residentId,
            Guid.CreateVersion7().ToString(),
            ReportsApi.CreateBody([Guid.CreateVersion7()]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await ReportsApi.ReadAsync(response);

        var published = await WaitPublishedAsync();
        Assert.Equal(0, published.Attempts);
        Assert.Equal(body.IncidentId.ToString(), published.AggregateId);

        var received = await KafkaFixture.ConsumeUntilAsync(
            kafka.BootstrapServers,
            Topics.IncidentEvents,
            message => message.Message.Value.Contains(body.IncidentId.ToString(), StringComparison.Ordinal),
            CancellationToken.None);

        Assert.NotNull(received);
        Assert.Equal(body.IncidentId.ToString(), received.Message.Key);

        var envelope = EventSerializer.Deserialize<EventEnvelope<IncidentCreatedV1>>(received.Message.Value);

        Assert.Equal(EventTypeNames.IncidentCreated, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
        Assert.Equal(body.IncidentId, envelope.Payload.IncidentId);
        Assert.Equal(body.ReportId, envelope.Payload.ReportId);
        Assert.Equal(residentId, envelope.Payload.ResidentId);
        Assert.Equal("WATER", envelope.Payload.CategoryCode);
    }

    private async Task<OutboxMessage> WaitPublishedAsync()
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);

        while (DateTimeOffset.UtcNow < deadline)
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();

            var message = await dbContext.Outbox.AsNoTracking().SingleAsync();

            if (message.PublishedAt is not null)
            {
                return message;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        Assert.Fail("Событие не опубликовано за 30 секунд.");
        return default!;
    }
}
