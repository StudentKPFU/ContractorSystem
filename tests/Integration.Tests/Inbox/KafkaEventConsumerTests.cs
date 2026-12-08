using System.Data;
using System.Globalization;
using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Messaging.Kafka;
using Contracts.Messaging.Outbox;
using DispatchService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Integration.Tests.Inbox;

/// <summary>
/// Проверяет потребителя: дедупликацию через Inbox, коммит оффсета после транзакции,
/// пропуск чужих событий и отправку безнадёжных сообщений в DLQ.
/// </summary>
/// <remarks>
/// Каждый тест работает в собственном топике и собственной consumer group: топик создаётся
/// заранее через Admin API, иначе потребитель может не увидеть его сразу после появления.
/// </remarks>
[Collection(MessagingCollection.Name)]
public sealed class KafkaEventConsumerTests(PostgresFixture postgres, KafkaFixture kafka) : IAsyncLifetime
{
    private readonly string _topic = $"inbox-test-{Guid.CreateVersion7():N}";
    private readonly string _groupId = $"inbox-test-{Guid.CreateVersion7():N}";
    private readonly List<IHostedService> _hostedServices = [];

    private ServiceProvider? _provider;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        await using (var dbContext = CreateContext())
        {
            await dbContext.Database.MigrateAsync();
            await dbContext.Database.ExecuteSqlRawAsync(HandledEvents.CreateSql);
        }

        await CreateTopicAsync(_topic);

        // DLQ создаём заранее: иначе первый прогон зависит от auto-create на брокере.
        await CreateTopicAsync($"{_topic}.dlq");
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        foreach (var service in _hostedServices)
        {
            await service.StopAsync(CancellationToken.None);
        }

        _hostedServices.Clear();

        if (_provider is not null)
        {
            await _provider.DisposeAsync();
        }
    }

    [Fact]
    public async Task Consume_SameEventTwice_HandlerRunsOnce()
    {
        await StartConsumerAsync(services => services.AddEventHandler<IncidentCreatedV1, RecordingEventHandler>());

        var envelope = CreateEnvelope();
        var json = EventSerializer.Serialize(envelope);
        var key = envelope.Payload.IncidentId.ToString();

        Produce(key, json);
        Produce(key, json);

        await WaitUntilAsync(
            async () => await CountRowsAsync("handled_events", envelope.EventId) == 1
                        && await CountInboxAsync(envelope.EventId) == 1,
            "событие обработано ровно один раз");

        // Даём потребителю время дочитать вторую доставку: эффекта быть не должно.
        await Task.Delay(TimeSpan.FromSeconds(1));

        Assert.Equal(1, await CountRowsAsync("handled_events", envelope.EventId));
        Assert.Equal(1, await CountInboxAsync(envelope.EventId));
    }

    [Fact]
    public async Task Consume_ForeignEventType_SkipsAndContinues()
    {
        await StartConsumerAsync(services => services.AddEventHandler<IncidentCreatedV1, RecordingEventHandler>());

        var foreignEventId = Guid.CreateVersion7();
        Produce("foreign", BuildEnvelopeJson(foreignEventId, "UnknownEvent"));

        var envelope = CreateEnvelope();
        Produce(envelope.Payload.IncidentId.ToString(), EventSerializer.Serialize(envelope));

        await WaitUntilAsync(
            async () => await CountRowsAsync("handled_events", envelope.EventId) == 1,
            "своё событие обработано после пропуска чужого");

        Assert.Equal(0, await CountRowsAsync("handled_events", foreignEventId));
    }

    [Fact]
    public async Task Consume_MalformedPayload_GoesToDeadLetter()
    {
        await StartConsumerAsync(services => services.AddEventHandler<IncidentCreatedV1, RecordingEventHandler>());

        const string Malformed = "{ это не json";
        Produce("broken", Malformed);

        var received = await KafkaFixture.ConsumeUntilAsync(
            kafka.BootstrapServers,
            $"{_topic}.dlq",
            message => message.Message.Value == Malformed,
            CancellationToken.None);

        Assert.NotNull(received);
    }

    [Fact]
    public async Task Consume_HandlerThrows_RetriesThenDeadLettersAndRollsBack()
    {
        await StartConsumerAsync(
            services => services.AddEventHandler<IncidentCreatedV1, FailingEventHandler>(),
            maxAttempts: 2);

        var envelope = CreateEnvelope();
        var json = EventSerializer.Serialize(envelope);
        Produce(envelope.Payload.IncidentId.ToString(), json);

        var received = await KafkaFixture.ConsumeUntilAsync(
            kafka.BootstrapServers,
            $"{_topic}.dlq",
            message => message.Message.Value.Contains(envelope.EventId.ToString(), StringComparison.Ordinal),
            CancellationToken.None);

        Assert.NotNull(received);

        // Транзакция откатывалась на каждой попытке: ни эффекта, ни отметки в Inbox.
        Assert.Equal(0, await CountRowsAsync("handled_events", envelope.EventId));
        Assert.Equal(0, await CountInboxAsync(envelope.EventId));
    }

    private async Task StartConsumerAsync(
        Action<IServiceCollection> registerHandlers,
        int maxAttempts = 3)
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Warning));
        services.AddDbContext<DispatchDbContext>(options => options.UseNpgsql(postgres.ConnectionString, npgsql => npgsql.UseNetTopologySuite()));

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Kafka:BootstrapServers"] = kafka.BootstrapServers,
                ["KafkaConsumer:GroupId"] = _groupId,
                ["KafkaConsumer:MaxAttempts"] = maxAttempts.ToString(CultureInfo.InvariantCulture),
                ["KafkaConsumer:RetryDelay"] = "00:00:00.100",
                ["KafkaConsumer:PollTimeout"] = "00:00:00.100",
            })
            .Build();

        services.AddKafkaConsumer<DispatchDbContext>(configuration);
        services.RemoveAll<IEventTopicResolver>();
        services.AddSingleton<IEventTopicResolver>(new FixedTopicResolver(_topic));
        registerHandlers(services);

        _provider = services.BuildServiceProvider();
        _hostedServices.AddRange(_provider.GetServices<IHostedService>());

        foreach (var service in _hostedServices)
        {
            await service.StartAsync(CancellationToken.None);
        }
    }

    private async Task CreateTopicAsync(string topic)
    {
        using var adminClient = new AdminClientBuilder(new AdminClientConfig
        {
            BootstrapServers = kafka.BootstrapServers,
        }).Build();

        try
        {
            await adminClient.CreateTopicsAsync(
            [
                new TopicSpecification
                {
                    Name = topic,
                    NumPartitions = 1,
                    ReplicationFactor = 1,
                },
            ]);
        }
        catch (CreateTopicsException exception)
            when (exception.Results.TrueForAll(result => result.Error.Code == ErrorCode.TopicAlreadyExists))
        {
            // Топик уже есть — это не ошибка.
        }
    }

    private void Produce(string key, string value)
    {
        using var producer = new ProducerBuilder<string, string>(new ProducerConfig
        {
            BootstrapServers = kafka.BootstrapServers,
        }).Build();

        producer.ProduceAsync(_topic, new Message<string, string> { Key = key, Value = value }, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
    }

    private DispatchDbContext CreateContext()
        => new(new DbContextOptionsBuilder<DispatchDbContext>()
            .UseNpgsql(postgres.ConnectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options);

    private async Task<int> CountInboxAsync(Guid eventId)
    {
        await using var dbContext = CreateContext();

        return await CountAsync(
            dbContext,
            "select count(*) from inbox where consumer_name = @consumer_name and event_id = @event_id",
            eventId,
            _groupId);
    }

    private async Task<int> CountRowsAsync(string tableName, Guid eventId)
    {
        await using var dbContext = CreateContext();

        return await CountAsync(
            dbContext,
            $"select count(*) from {tableName} where event_id = @event_id",
            eventId);
    }

    private static async Task<int> CountAsync(
        DbContext dbContext,
        string sql,
        Guid eventId,
        string? consumerName = null)
    {
        var connection = dbContext.Database.GetDbConnection();

        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        var eventIdParameter = command.CreateParameter();
        eventIdParameter.ParameterName = "event_id";
        eventIdParameter.Value = eventId;
        command.Parameters.Add(eventIdParameter);

        if (consumerName is not null)
        {
            var consumerNameParameter = command.CreateParameter();
            consumerNameParameter.ParameterName = "consumer_name";
            consumerNameParameter.Value = consumerName;
            command.Parameters.Add(consumerNameParameter);
        }

        var scalar = await command.ExecuteScalarAsync();

        return Convert.ToInt32(scalar, CultureInfo.InvariantCulture);
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition, string description)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);

        while (DateTimeOffset.UtcNow < deadline)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(200));
        }

        Assert.Fail($"Не дождались условия: {description}.");
    }

    private static EventEnvelope<IncidentCreatedV1> CreateEnvelope()
        => EventEnvelope<IncidentCreatedV1>.Create(
            new IncidentCreatedV1
            {
                IncidentId = Guid.CreateVersion7(),
                ReportId = Guid.CreateVersion7(),
                CategoryCode = "HEATING",
                Latitude = 55.75,
                Longitude = 37.61,
                RegisteredAt = DateTimeOffset.UtcNow,
            },
            correlationId: Guid.CreateVersion7());

    private static string BuildEnvelopeJson(Guid eventId, string eventType)
        => JsonSerializer.Serialize(new
        {
            eventId,
            eventType,
            eventVersion = 1,
            occurredAt = DateTimeOffset.UtcNow,
            correlationId = Guid.CreateVersion7(),
            payload = new { },
        });
}
