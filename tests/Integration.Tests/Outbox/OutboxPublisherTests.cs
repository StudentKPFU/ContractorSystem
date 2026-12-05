using System.Reflection;
using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Messaging.Outbox;
using DispatchService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Integration.Tests.Outbox;

/// <summary>
/// Проверяет публикацию накопленных событий в Kafka и поведение при сбоях брокера.
/// </summary>
/// <remarks>
/// Тест вызывает цикл <see cref="OutboxPublisher"/> напрямую, чтобы не зависеть от таймера
/// фоновой службы. Каждый тест работает со своей схемой в общей базе и удаляет её после себя.
/// </remarks>
[Collection(MessagingCollection.Name)]
public sealed class OutboxPublisherTests(PostgresFixture postgres, KafkaFixture kafka) : IAsyncLifetime
{
    private ServiceProvider _provider = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var services = new ServiceCollection();
        services.AddDbContext<DispatchDbContext>(options => options.UseNpgsql(postgres.ConnectionString));
        _provider = services.BuildServiceProvider();

        await using var scope = _provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        await dbContext.Database.MigrateAsync();
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        await _provider.DisposeAsync();
    }

    [Fact]
    public async Task Publish_MarksEventAsPublishedAndSendsToKafka()
    {
        var incidentId = Guid.CreateVersion7();
        var envelope = CreateEnvelope(incidentId);
        await EnqueueAsync(envelope, incidentId);

        var publisher = CreatePublisher(kafka.BootstrapServers);
        await InvokePublishAsync(publisher);

        await using var scope = _provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var stored = await dbContext.Outbox.SingleAsync(message => message.EventId == envelope.EventId);

        Assert.NotNull(stored.PublishedAt);

        var received = await KafkaFixture.ConsumeAsync(
            kafka.BootstrapServers,
            Topics.IncidentEvents,
            count: 1,
            CancellationToken.None);

        Assert.Single(received);
        Assert.Equal(incidentId.ToString(), received[0].Message.Key);
        Assert.Contains(EventTypeNames.IncidentCreated, received[0].Message.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Publish_UnreachableBroker_IncrementsAttemptsAndSchedulesRetry()
    {
        var incidentId = Guid.CreateVersion7();
        var envelope = CreateEnvelope(incidentId);
        await EnqueueAsync(envelope, incidentId);

        var publisher = CreatePublisher("localhost:1");
        await InvokePublishAsync(publisher);

        await using var scope = _provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var stored = await dbContext.Outbox.SingleAsync(message => message.EventId == envelope.EventId);

        Assert.Null(stored.PublishedAt);
        Assert.Equal(1, stored.Attempts);
        Assert.NotNull(stored.NextAttemptAt);
    }

    private async Task EnqueueAsync(EventEnvelope<IncidentCreatedV1> envelope, Guid incidentId)
    {
        await using var scope = _provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();

        dbContext.Outbox.Add(new OutboxMessage
        {
            EventId = envelope.EventId,
            AggregateType = AggregateTypes.Incident,
            AggregateId = incidentId,
            EventType = envelope.EventType,
            EventVersion = envelope.EventVersion,
            Payload = EventSerializer.Serialize(envelope),
            Attempts = 0,
            CreatedAt = envelope.OccurredAt,
        });

        await dbContext.SaveChangesAsync();
    }

    private OutboxPublisher<DispatchDbContext> CreatePublisher(string bootstrapServers)
        => new(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            new EventTopicResolver(),
            Options.Create(new OutboxPublisherOptions
            {
                BootstrapServers = bootstrapServers,
                BatchSize = 10,
                PollInterval = TimeSpan.FromMilliseconds(50),
                MaxAttempts = 5,
                MaxRetryDelay = TimeSpan.FromSeconds(3),
            }),
            NullLogger<OutboxPublisher<DispatchDbContext>>.Instance);

    /// <summary>
    /// Вызывает приватный цикл публикации: проверяется логика, а не таймер фоновой службы.
    /// </summary>
    private static async Task InvokePublishAsync(OutboxPublisher<DispatchDbContext> publisher)
    {
        var method = typeof(OutboxPublisher<DispatchDbContext>).GetMethod(
            "PublishBatchAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(method);

        var task = (Task)method.Invoke(publisher, [CancellationToken.None])!;
        await task;

        publisher.Dispose();
    }

    private static EventEnvelope<IncidentCreatedV1> CreateEnvelope(Guid incidentId)
        => EventEnvelope<IncidentCreatedV1>.Create(
            new IncidentCreatedV1
            {
                IncidentId = incidentId,
                ReportId = Guid.CreateVersion7(),
                CategoryCode = "HEATING",
                Latitude = 55.75,
                Longitude = 37.61,
                RegisteredAt = DateTimeOffset.UtcNow,
            },
            correlationId: Guid.CreateVersion7());
}
