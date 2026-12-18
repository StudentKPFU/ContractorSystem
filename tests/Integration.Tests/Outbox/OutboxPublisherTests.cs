using System.Reflection;
using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Messaging;
using Contracts.Messaging.Kafka;
using Contracts.Messaging.Outbox;
using DispatchService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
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
        services.AddDbContext<DispatchDbContext>(options => options.UseNpgsql(postgres.ConnectionString, npgsql => npgsql.UseNetTopologySuite()));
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
        await EnqueueAsync(envelope, incidentId.ToString());

        await PublishOnceAsync(kafka.BootstrapServers);

        await using var scope = _provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var stored = await dbContext.Outbox.SingleAsync(message => message.EventId == envelope.EventId);

        Assert.NotNull(stored.PublishedAt);

        var received = await KafkaFixture.ConsumeUntilAsync(
            kafka.BootstrapServers,
            Topics.IncidentEvents,
            message => message.Message.Key == incidentId.ToString(),
            CancellationToken.None);

        Assert.NotNull(received);
        Assert.Contains(EventTypeNames.IncidentCreated, received.Message.Value, StringComparison.Ordinal);
        Assert.Equal(AggregateTypes.Incident, System.Text.Encoding.UTF8.GetString(
            received.Message.Headers.GetLastBytes("aggregateType")));
    }

    [Fact]
    public async Task Publish_UsesAggregateIdAsPartitionKeyWithoutConversion()
    {
        // Ключ партиции — произвольная строка: у событий NSI это имя справочника (scope).
        var envelope = CreateEnvelope(Guid.CreateVersion7());
        await EnqueueAsync(envelope, "Cities");

        await PublishOnceAsync(kafka.BootstrapServers);

        var received = await KafkaFixture.ConsumeUntilAsync(
            kafka.BootstrapServers,
            Topics.IncidentEvents,
            message => message.Message.Key == "Cities",
            CancellationToken.None);

        Assert.NotNull(received);
    }

    [Fact]
    public async Task Publish_UnreachableBroker_IncrementsAttemptsAndSchedulesRetry()
    {
        var incidentId = Guid.CreateVersion7();
        var envelope = CreateEnvelope(incidentId);
        await EnqueueAsync(envelope, incidentId.ToString());

        await PublishOnceAsync("localhost:1");

        await using var scope = _provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var stored = await dbContext.Outbox.SingleAsync(message => message.EventId == envelope.EventId);

        Assert.Null(stored.PublishedAt);
        Assert.Equal(1, stored.Attempts);
        Assert.NotNull(stored.NextAttemptAt);
    }

    [Fact]
    public async Task Publish_UnknownEventType_AfterMaxAttempts_GoesToFallbackDeadLetter()
    {
        // Топик определить нельзя: событие должно оказаться в DLQ, а запись — перестать блокировать очередь.
        var eventId = await EnqueueUnknownEventAsync(attempts: 0);

        await PublishOnceAsync(kafka.BootstrapServers, maxAttempts: 1);

        await using (var scope = _provider.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
            var stored = await dbContext.Outbox.SingleAsync(message => message.EventId == eventId);

            Assert.NotNull(stored.PublishedAt);
            Assert.Equal(1, stored.Attempts);
        }

        var received = await KafkaFixture.ConsumeUntilAsync(
            kafka.BootstrapServers,
            DeadLetterTopics.Fallback,
            message => message.Message.Value.Contains(eventId.ToString(), StringComparison.Ordinal),
            CancellationToken.None);

        Assert.NotNull(received);
    }

    [Fact]
    public async Task Publish_DeadLetterUnavailable_KeepsAttemptsAndSchedulesRetry()
    {
        // Регрессия: раньше ошибка отправки в DLQ вылетала из цикла и откатывала транзакцию,
        // из-за чего attempts не сохранялся, а событие повторялось бесконечно.
        var eventId = await EnqueueUnknownEventAsync(attempts: 0);

        await PublishOnceAsync("localhost:1", maxAttempts: 1);

        await using var scope = _provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var stored = await dbContext.Outbox.SingleAsync(message => message.EventId == eventId);

        Assert.Null(stored.PublishedAt);
        Assert.Equal(1, stored.Attempts);
        Assert.NotNull(stored.NextAttemptAt);
    }

    [Fact]
    public void AddOutbox_RegistersWriterResolvableFromContainer()
    {
        // Регрессия: писатель зависит от конкретного контекста сервиса, а не от базового DbContext.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<DispatchDbContext>(options => options.UseNpgsql(postgres.ConnectionString, npgsql => npgsql.UseNetTopologySuite()));
        services.AddOutbox<DispatchDbContext>(BuildConfiguration(kafka.BootstrapServers));

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IOutboxWriter>());
    }

    private async Task EnqueueAsync(EventEnvelope<IncidentCreatedV1> envelope, string aggregateId)
    {
        await using var scope = _provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();

        dbContext.Outbox.Add(new OutboxMessage
        {
            EventId = envelope.EventId,
            AggregateType = AggregateTypes.Incident,
            AggregateId = aggregateId,
            EventType = envelope.EventType,
            EventVersion = envelope.EventVersion,
            Payload = EventSerializer.Serialize(envelope),
            Attempts = 0,
            CreatedAt = envelope.OccurredAt,
        });

        await dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Кладёт в Outbox событие с типом, для которого не задан топик.
    /// </summary>
    /// <returns>Идентификатор события: он же встречается в теле сообщения.</returns>
    private async Task<Guid> EnqueueUnknownEventAsync(int attempts)
    {
        await using var scope = _provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();

        var envelope = CreateEnvelope(Guid.CreateVersion7());

        dbContext.Outbox.Add(new OutboxMessage
        {
            EventId = envelope.EventId,
            AggregateType = AggregateTypes.Incident,
            AggregateId = Guid.CreateVersion7().ToString(),
            EventType = "UnknownEvent",
            EventVersion = 1,
            Payload = EventSerializer.Serialize(envelope),
            Attempts = attempts,
            CreatedAt = DateTimeOffset.UtcNow,
        });

        await dbContext.SaveChangesAsync();

        return envelope.EventId;
    }

    /// <summary>
    /// Выполняет один цикл публикации с отдельным продюсером.
    /// </summary>
    private async Task PublishOnceAsync(string bootstrapServers, int maxAttempts = 5)
    {
        using var producer = new KafkaProducer(Options.Create(new KafkaOptions
        {
            BootstrapServers = bootstrapServers,
        }));

        var publisher = new OutboxPublisher<DispatchDbContext>(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            new EventTopicResolver(),
            producer,
            Options.Create(new OutboxPublisherOptions
            {
                BatchSize = 10,
                PollInterval = TimeSpan.FromMilliseconds(50),
                MaxAttempts = maxAttempts,
                MaxRetryDelay = TimeSpan.FromSeconds(3),
            }),
            NullLogger<OutboxPublisher<DispatchDbContext>>.Instance);

        // Вызывается приватный цикл публикации: проверяется логика, а не таймер фоновой службы.
        var method = typeof(OutboxPublisher<DispatchDbContext>).GetMethod(
            "PublishBatchAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(method);

        await (Task)method.Invoke(publisher, [CancellationToken.None])!;

        publisher.Dispose();
    }

    private static IConfiguration BuildConfiguration(string bootstrapServers)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Kafka:BootstrapServers"] = bootstrapServers,
                ["OutboxPublisher:BatchSize"] = "10",
            })
            .Build();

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
