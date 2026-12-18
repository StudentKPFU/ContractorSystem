using Confluent.Kafka;
using System.Text;
using AuditService.Infrastructure.ClickHouse;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AuditService.Infrastructure.Kafka;

/// <summary>Копирует бизнес-события Kafka в ClickHouse с ручным подтверждением offsets.</summary>
public sealed class AuditKafkaConsumer(
    ClickHouseEventStoreWriter eventStore,
    IOptions<AuditKafkaOptions> options,
    ILogger<AuditKafkaConsumer> logger) : BackgroundService
{
    private readonly AuditKafkaOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var consumer = new ConsumerBuilder<string, byte[]>(new ConsumerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            GroupId = _options.GroupId,
            EnableAutoCommit = false,
            EnableAutoOffsetStore = false,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            MaxPollIntervalMs = 300_000,
        })
            .SetValueDeserializer(Deserializers.ByteArray)
            .Build();

        consumer.Subscribe(_options.Topics);
        logger.LogInformation(
            "Audit consumer group {GroupId} subscribed to {Topics}.",
            _options.GroupId,
            string.Join(", ", _options.Topics));

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                ConsumeResult<string, byte[]>? result;
                try
                {
                    result = consumer.Consume(TimeSpan.FromMilliseconds(200));
                }
                catch (ConsumeException exception)
                {
                    logger.LogWarning(exception, "Kafka consume failed; retrying.");
                    await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                    continue;
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }

                if (result is null || result.IsPartitionEOF)
                {
                    continue;
                }

                await ProcessAsync(result, consumer, stoppingToken);
            }
        }
        finally
        {
            try
            {
                consumer.Close();
            }
            catch (KafkaException exception)
            {
                logger.LogWarning(exception, "Kafka consumer close failed.");
            }
        }
    }

    private async Task ProcessAsync(
        ConsumeResult<string, byte[]> result,
        IConsumer<string, byte[]> consumer,
        CancellationToken cancellationToken)
    {
        var rawValue = result.Message.Value ?? [];
        var partition = checked((uint)result.Partition.Value);
        var offset = checked((ulong)result.Offset.Value);
        var aggregateTypeBytes = result.Message.Headers?.LastOrDefault(header => header.Key == "aggregateType")?.GetValueBytes();
        var aggregateType = aggregateTypeBytes is { Length: > 0 and <= 512 }
            ? Encoding.UTF8.GetString(aggregateTypeBytes) : null;

        var isValid = AuditEnvelopeParser.TryParse(
            rawValue,
            result.Topic,
            partition,
            offset,
            result.Message.Key,
            out var eventRow,
            out var parseError,
            aggregateType);

        while (true)
        {
            try
            {
                if (isValid)
                {
                    await eventStore.WriteEventAsync(eventRow!, cancellationToken);
                }
                else
                {
                    await eventStore.WriteFailureAsync(
                        new AuditIngestFailureRow(
                            result.Topic,
                            partition,
                            offset,
                            Convert.ToBase64String(rawValue),
                            parseError),
                        cancellationToken);

                    logger.LogError(
                        "Invalid event envelope stored in quarantine: topic {Topic}, partition {Partition}, offset {Offset}, reason {Reason}.",
                        result.Topic,
                        partition,
                        offset,
                        parseError);
                }

                break;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(
                    exception,
                    "ClickHouse write failed for topic {Topic}, partition {Partition}, offset {Offset}; offset remains uncommitted.",
                    result.Topic,
                    partition,
                    offset);

                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            }
        }

        try
        {
            consumer.Commit(result);
        }
        catch (KafkaException exception)
        {
            logger.LogWarning(
                exception,
                "Could not commit Kafka offset for {Topic}[{Partition}] at {Offset}; ClickHouse already has the row and redelivery is safe.",
                result.Topic,
                partition,
                offset);
        }
    }
}
