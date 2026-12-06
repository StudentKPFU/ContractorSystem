using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Contracts.Events;
using Contracts.Messaging.Inbox;
using Contracts.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Contracts.Messaging.Kafka;

/// <summary>
/// Читает события из Kafka и передаёт их обработчикам, зарегистрированным через
/// <c>AddEventHandler</c>.
/// </summary>
/// <remarks>
/// Порядок обработки одного сообщения:
/// <list type="number">
/// <item>определить тип события и найти обработчик; событие, адресованное другому сервису, пропускается;</item>
/// <item>открыть транзакцию и отметить событие в <c>inbox</c>; повторная доставка даёт пропуск;</item>
/// <item>выполнить обработчик и сохранить изменения;</item>
/// <item>закоммитить транзакцию, и только после этого — оффсет.</item>
/// </list>
/// Настройка <c>EnableAutoCommit</c> выключена: иначе закладка могла бы сдвинуться раньше
/// транзакции БД, и событие потерялось бы при сбое.
/// </remarks>
/// <typeparam name="TContext">Контекст базы сервиса.</typeparam>
/// <param name="scopeFactory">Создаёт scope на каждую попытку обработки.</param>
/// <param name="handlers">Зарегистрированные обработчики событий.</param>
/// <param name="topicResolver">Определяет топик по имени события.</param>
/// <param name="kafkaOptions">Общие настройки подключения.</param>
/// <param name="consumerOptions">Настройки потребителя.</param>
/// <param name="producer">Продюсер для отправки безнадёжных сообщений в DLQ.</param>
/// <param name="logger">Логгер.</param>
public sealed class KafkaEventConsumer<TContext>(
    IServiceScopeFactory scopeFactory,
    IEnumerable<EventHandlerDescriptor> handlers,
    IEventTopicResolver topicResolver,
    IOptions<KafkaOptions> kafkaOptions,
    IOptions<KafkaConsumerOptions> consumerOptions,
    KafkaProducer producer,
    ILogger<KafkaEventConsumer<TContext>> logger) : BackgroundService
    where TContext : DbContext
{
    private readonly KafkaOptions _kafkaOptions = kafkaOptions.Value;
    private readonly KafkaConsumerOptions _consumerOptions = consumerOptions.Value;

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(_consumerOptions.GroupId, nameof(KafkaConsumerOptions.GroupId));

        var handlerMap = handlers.ToDictionary(handler => handler.EventType, StringComparer.Ordinal);

        if (handlerMap.Count == 0)
        {
            logger.LogWarning("Ни одного обработчика событий не зарегистрировано: потребитель не запущен.");
            return;
        }

        // Топики не перечисляются в конфигурации: они выводятся из событий, которые сервис умеет
        // обрабатывать. Неизвестное событие здесь — ошибка конфигурации, лучше упасть на старте.
        var topics = handlerMap.Keys
            .Select(eventType => topicResolver.Resolve(eventType))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        using var consumer = BuildConsumer();
        consumer.Subscribe(topics);

        logger.LogInformation(
            "Потребитель {GroupId} запущен. Топики: {Topics}.",
            _consumerOptions.GroupId,
            string.Join(", ", topics));

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                ConsumeResult<string, string>? result;

                try
                {
                    result = consumer.Consume(_consumerOptions.PollTimeout);
                }
                catch (ConsumeException exception)
                {
                    logger.LogWarning(exception, "Ошибка чтения из Kafka. Продолжаем работу.");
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

                try
                {
                    await ProcessAsync(result, consumer, handlerMap, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
        finally
        {
            try
            {
                consumer.Close();
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Ошибка при закрытии потребителя.");
            }
        }
    }

    private IConsumer<string, string> BuildConsumer()
        => new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = _kafkaOptions.BootstrapServers,
            GroupId = _consumerOptions.GroupId,

            // Закладку двигаем только руками и только после коммита транзакции БД.
            EnableAutoCommit = false,
            AutoOffsetReset = _consumerOptions.AutoOffsetReset,
            MaxPollIntervalMs = (int)_consumerOptions.MaxPollInterval.TotalMilliseconds,
        }).Build();

    private async Task ProcessAsync(
        ConsumeResult<string, string> result,
        IConsumer<string, string> consumer,
        Dictionary<string, EventHandlerDescriptor> handlerMap,
        CancellationToken cancellationToken)
    {
        var json = result.Message.Value;

        if (!TryReadMetadata(json, out var metadata, out var error))
        {
            logger.LogError(
                "Сообщение из топика {Topic}, партиция {Partition}, оффсет {Offset} не является конвертом события: {Error}.",
                result.Topic,
                result.Partition.Value,
                result.Offset.Value,
                error);

            await DeadLetterAsync(result, json, error, cancellationToken);
            SafeCommit(consumer, result);
            return;
        }

        if (!handlerMap.TryGetValue(metadata.EventType, out var descriptor))
        {
            // Топик общий для нескольких сервисов: событие просто адресовано не нам.
            logger.LogDebug(
                "Событие {EventType} (оффсет {Offset}) не адресовано сервису: обработчик не зарегистрирован.",
                metadata.EventType,
                result.Offset.Value);

            SafeCommit(consumer, result);
            return;
        }

        using var correlation = CorrelationContext.BeginScope(metadata.CorrelationId);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<TContext>();
                var inbox = scope.ServiceProvider.GetRequiredService<IInboxGuard>();

                await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

                if (!await inbox.TryProcessAsync(
                        _consumerOptions.GroupId,
                        metadata.EventId,
                        metadata.EventType,
                        cancellationToken))
                {
                    await transaction.CommitAsync(cancellationToken);

                    logger.LogDebug(
                        "Событие {EventId} уже обработано группой {GroupId}: повторный эффект не выполняется.",
                        metadata.EventId,
                        _consumerOptions.GroupId);

                    SafeCommit(consumer, result);
                    return;
                }

                var adapter = (IEventHandlerAdapter)scope.ServiceProvider.GetRequiredService(descriptor.AdapterType);
                await adapter.HandleAsync(json, cancellationToken);

                await dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                logger.LogInformation(
                    "Событие {EventId} типа {EventType} обработано группой {GroupId}.",
                    metadata.EventId,
                    metadata.EventType,
                    _consumerOptions.GroupId);

                SafeCommit(consumer, result);
                return;
            }
            catch (JsonException exception)
            {
                logger.LogError(
                    exception,
                    "Событие {EventId} типа {EventType} не соответствует контракту.",
                    metadata.EventId,
                    metadata.EventType);

                await DeadLetterAsync(result, json, $"контракт: {exception.Message}", cancellationToken);
                SafeCommit(consumer, result);
                return;
            }
            catch (Exception exception) when (attempt < _consumerOptions.MaxAttempts)
            {
                logger.LogWarning(
                    exception,
                    "Ошибка обработки события {EventId} (попытка {Attempt} из {MaxAttempts}). Повтор.",
                    metadata.EventId,
                    attempt,
                    _consumerOptions.MaxAttempts);

                await Task.Delay(_consumerOptions.RetryDelay * attempt, cancellationToken);
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Событие {EventId} типа {EventType} не обработано за {MaxAttempts} попыток. Отправка в DLQ.",
                    metadata.EventId,
                    metadata.EventType,
                    _consumerOptions.MaxAttempts);

                await DeadLetterAsync(result, json, exception.Message, cancellationToken);
                SafeCommit(consumer, result);
                return;
            }
        }
    }

    /// <summary>
    /// Отправляет сообщение в DLQ-топик основного топика.
    /// </summary>
    /// <remarks>
    /// Если DLQ недоступен, оффсет коммитить нельзя: это означало бы потерять событие.
    /// Исключение останавливает хост — лучше явная остановка, чем тихая потеря.
    /// </remarks>
    private async Task DeadLetterAsync(
        ConsumeResult<string, string> result,
        string json,
        string reason,
        CancellationToken cancellationToken)
    {
        var deadLetterTopic = DeadLetterTopics.For(result.Topic);

        try
        {
            await producer.ProduceAsync(
                deadLetterTopic,
                new Message<string, string>
                {
                    Key = result.Message.Key,
                    Value = json,
                    Headers =
                    [
                        new Header("originalTopic", Encoding.UTF8.GetBytes(result.Topic)),
                        new Header("originalOffset", Encoding.UTF8.GetBytes(result.Offset.Value.ToString())),
                        new Header("failure", Encoding.UTF8.GetBytes(reason)),
                    ],
                },
                cancellationToken);

            logger.LogWarning(
                "Событие из топика {Topic} (оффсет {Offset}) отправлено в {DeadLetterTopic}.",
                result.Topic,
                result.Offset.Value,
                deadLetterTopic);
        }
        catch (Exception exception)
        {
            logger.LogCritical(
                exception,
                "Не удалось отправить событие из {Topic} (оффсет {Offset}) в {DeadLetterTopic}. " +
                "Потребитель останавливается: коммит оффсета потерял бы событие.",
                result.Topic,
                result.Offset.Value,
                deadLetterTopic);

            throw;
        }
    }

    private void SafeCommit(IConsumer<string, string> consumer, ConsumeResult<string, string> result)
    {
        try
        {
            consumer.Commit(result);
        }
        catch (KafkaException exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось закоммитить оффсет {Offset} партиции {Partition}. " +
                "Сообщение будет доставлено повторно; Inbox защитит от повторного эффекта.",
                result.Offset.Value,
                result.Partition.Value);
        }
    }

    private static bool TryReadMetadata(string json, out EnvelopeMetadata metadata, out string error)
    {
        metadata = default;
        error = string.Empty;

        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            error = exception.Message;
            return false;
        }

        using (document)
        {
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                error = "сообщение не является JSON-объектом";
                return false;
            }

            if (!root.TryGetProperty("eventId", out var eventIdElement)
                || !Guid.TryParse(eventIdElement.GetString(), out var eventId))
            {
                error = "нет корректного поля eventId";
                return false;
            }

            if (!root.TryGetProperty("eventType", out var eventTypeElement)
                || eventTypeElement.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(eventTypeElement.GetString()))
            {
                error = "нет корректного поля eventType";
                return false;
            }

            var correlationId = root.TryGetProperty("correlationId", out var correlationElement)
                                && Guid.TryParse(correlationElement.GetString(), out var parsedCorrelationId)
                ? parsedCorrelationId
                : Guid.CreateVersion7();

            metadata = new EnvelopeMetadata(eventId, correlationId, eventTypeElement.GetString()!);
            return true;
        }
    }

    /// <summary>Метаданные конверта, нужные для дедупликации и корреляции.</summary>
    private readonly record struct EnvelopeMetadata(Guid EventId, Guid CorrelationId, string EventType);
}
