using System.Text.Json;
using Confluent.Kafka;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NotifyService.Application.Notifications;

namespace NotifyService.Infrastructure.Kafka;

/// <summary>Читает бизнес-события Kafka и отправляет SignalR-сигналы подписчикам.</summary>
/// <param name="routing">Маршрутизация событий в группы.</param>
/// <param name="options">Настройки Kafka.</param>
/// <param name="logger">Журнал.</param>
public sealed class NotifyKafkaConsumer(
    NotificationRoutingService routing,
    IOptions<NotifyKafkaOptions> options,
    ILogger<NotifyKafkaConsumer> logger) : BackgroundService
{
    private readonly NotifyKafkaOptions _options = options.Value;

    /// <inheritdoc />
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

        var topics = _options.Topics ?? [];
        consumer.Subscribe(topics);
        logger.LogInformation(
            "Notify consumer group {GroupId} subscribed to {Topics}.",
            _options.GroupId,
            string.Join(", ", topics));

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

        try
        {
            using var document = JsonDocument.Parse(rawValue);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("eventType", out var eventTypeElement)
                || eventTypeElement.ValueKind != JsonValueKind.String
                || !root.TryGetProperty("payload", out var payload)
                || payload.ValueKind != JsonValueKind.Object)
            {
                logger.LogWarning(
                    "Notify: событие в {Topic} без eventType/payload пропущено.",
                    result.Topic);
            }
            else
            {
                await routing.RouteAsync(
                    eventTypeElement.GetString()!,
                    payload,
                    cancellationToken);
            }
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Notify: некорректный JSON в {Topic}; сообщение пропущено.", result.Topic);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Notify: ошибка обработки события из {Topic}.", result.Topic);
        }

        try
        {
            consumer.Commit(result);
        }
        catch (KafkaException exception)
        {
            logger.LogWarning(exception, "Notify: не удалось подтвердить offset {Offset}.", result.Offset);
        }
    }
}
