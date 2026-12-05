using System.Text;
using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Contracts.Messaging.Outbox;

/// <summary>
/// Публикует накопленные события из таблицы <c>outbox</c> в Kafka.
/// </summary>
/// <remarks>
/// Каждый цикл забирает пачку неопубликованных записей в транзакции с
/// <c>FOR UPDATE SKIP LOCKED</c>: несколько реплик сервиса не мешают друг другу и не публикуют
/// одно и то же. Ошибка публикации не откатывает запись —
/// увеличивается <see cref="OutboxMessage.Attempts"/> и откладывается следующий повтор.
/// После исчерпания попыток событие уходит в DLQ, а запись помечается опубликованной,
/// чтобы не блокировать очередь.
/// </remarks>
/// <param name="scopeFactory">Создаёт scope с контекстом базы сервиса.</param>
/// <param name="topicResolver">Определяет топик по имени события.</param>
/// <param name="options">Настройки публикатора.</param>
/// <param name="logger">Логгер.</param>
public sealed class OutboxPublisher<TContext>(
    IServiceScopeFactory scopeFactory,
    IEventTopicResolver topicResolver,
    IOptions<OutboxPublisherOptions> options,
    ILogger<OutboxPublisher<TContext>> logger) : BackgroundService
    where TContext : DbContext
{
    private readonly OutboxPublisherOptions _options = options.Value;
    private IProducer<string, string>? _producer;

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Публикатор Outbox запущен. Интервал опроса {Interval}.", _options.PollInterval);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var published = await PublishBatchAsync(stoppingToken);

                if (published == 0)
                {
                    await Task.Delay(_options.PollInterval, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Сбой цикла публикации Outbox. Повтор через {Interval}.", _options.PollInterval);
                await Task.Delay(_options.PollInterval, stoppingToken);
            }
        }
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        _producer?.Dispose();
        base.Dispose();
    }

    /// <inheritdoc />
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _producer?.Flush(TimeSpan.FromSeconds(5));

        await base.StopAsync(cancellationToken);
    }

    private async Task<int> PublishBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TContext>();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var batch = await dbContext
            .Set<OutboxMessage>()
            .FromSql(
                $"""
                 SELECT * FROM outbox
                 WHERE published_at IS NULL
                   AND (next_attempt_at IS NULL OR next_attempt_at <= {now})
                 ORDER BY id
                 LIMIT {_options.BatchSize}
                 FOR UPDATE SKIP LOCKED
                 """)
            .ToListAsync(cancellationToken);

        if (batch.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return 0;
        }

        var published = 0;

        foreach (var message in batch)
        {
            var topic = TryResolveTopic(message);

            if (topic is null)
            {
                // Топик неизвестен: отправлять некуда, но bookkeeping обязателен — иначе событие
                // останется навсегда в начале очереди и будет повторяться на каждом цикле.
                await HandleFailureAsync(
                    dbContext,
                    message,
                    topic: null,
                    new InvalidOperationException($"Для события '{message.EventType}' не задан топик Kafka."),
                    now,
                    cancellationToken);

                continue;
            }

            try
            {
                await PublishAsync(topic, message, cancellationToken);
                await MarkPublishedAsync(dbContext, message.EventId, now, cancellationToken);
                published++;
            }
            catch (Exception exception)
            {
                await HandleFailureAsync(dbContext, message, topic, exception, now, cancellationToken);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return published;
    }

    private string? TryResolveTopic(OutboxMessage message)
    {
        try
        {
            return topicResolver.Resolve(message.EventType);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError(
                exception,
                "Событие {EventId} типа {EventType}: топик не определён, будет отправлено в {DeadLetterTopic}.",
                message.EventId,
                message.EventType,
                DeadLetterTopics.Fallback);

            return null;
        }
    }

    private IProducer<string, string> EnsureProducer()
    {
        return _producer ??= new ProducerBuilder<string, string>(new ProducerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            EnableIdempotence = true,
            Acks = Acks.All,

            // Ограничиваем ожидание брокера: со значениями по умолчанию (300 секунд) зависший
            // брокер останавливает публикацию всех остальных событий очереди.
            MessageTimeoutMs = (int)_options.MessageTimeout.TotalMilliseconds,
            RequestTimeoutMs = (int)_options.RequestTimeout.TotalMilliseconds,
        }).Build();
    }

    private async Task PublishAsync(string topic, OutboxMessage message, CancellationToken cancellationToken)
    {
        var producer = EnsureProducer();

        await producer.ProduceAsync(
            topic,
            new Message<string, string>
            {
                Key = message.AggregateId,
                Value = message.Payload,
                Headers =
                [
                    new Header("eventId", message.EventId.ToByteArray()),
                    new Header("eventType", Encoding.UTF8.GetBytes(message.EventType)),
                ],
            },
            cancellationToken);
    }

    private static Task<int> MarkPublishedAsync(
        DbContext dbContext,
        Guid eventId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
        => dbContext
            .Set<OutboxMessage>()
            .Where(message => message.EventId == eventId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(message => message.PublishedAt, now),
                cancellationToken);

    private async Task HandleFailureAsync(
        DbContext dbContext,
        OutboxMessage message,
        string? topic,
        Exception exception,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var attempts = message.Attempts + 1;

        if (attempts < _options.MaxAttempts)
        {
            var delaySeconds = Math.Min(Math.Pow(2, attempts), _options.MaxRetryDelay.TotalSeconds);
            var nextAttemptAt = now.AddSeconds(delaySeconds);

            logger.LogWarning(
                exception,
                "Публикация события {EventId} типа {EventType} не удалась. Попытка {Attempts}, повтор в {NextAttemptAt}.",
                message.EventId,
                message.EventType,
                attempts,
                nextAttemptAt);

            await TryUpdateAsync(dbContext, message.EventId, attempts, nextAttemptAt, publishedAt: null, cancellationToken);
            return;
        }

        // Попытки исчерпаны. Отправка в DLQ может не удаться (брокер недоступен, топик не создан) —
        // это не повод терять учёт попыток: bookkeeping выполняется в любом случае, иначе событие
        // навсегда остаётся в очереди и повторяется на каждом цикле.
        var deadLetterTopic = topic is null ? DeadLetterTopics.Fallback : DeadLetterTopics.For(topic);

        try
        {
            await PublishToDeadLetterAsync(deadLetterTopic, topic, message, exception, cancellationToken);

            logger.LogError(
                exception,
                "Событие {EventId} типа {EventType} не опубликовано за {Attempts} попыток. Отправлено в {DeadLetterTopic}.",
                message.EventId,
                message.EventType,
                attempts,
                deadLetterTopic);

            await TryUpdateAsync(dbContext, message.EventId, attempts, nextAttemptAt: null, now, cancellationToken);
        }
        catch (Exception deadLetterException)
        {
            var nextAttemptAt = now.Add(_options.MaxRetryDelay);

            logger.LogError(
                deadLetterException,
                "Событие {EventId} типа {EventType}: не удалось отправить в {DeadLetterTopic} после {Attempts} попыток. Повтор в {NextAttemptAt}.",
                message.EventId,
                message.EventType,
                deadLetterTopic,
                attempts,
                nextAttemptAt);

            await TryUpdateAsync(dbContext, message.EventId, attempts, nextAttemptAt, publishedAt: null, cancellationToken);
        }
    }

    private async Task PublishToDeadLetterAsync(
        string deadLetterTopic,
        string? originalTopic,
        OutboxMessage message,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var producer = EnsureProducer();

        await producer.ProduceAsync(
            deadLetterTopic,
            new Message<string, string>
            {
                Key = message.AggregateId,
                Value = message.Payload,
                Headers =
                [
                    new Header("eventId", message.EventId.ToByteArray()),
                    new Header("eventType", Encoding.UTF8.GetBytes(message.EventType)),
                    new Header("originalTopic", Encoding.UTF8.GetBytes(originalTopic ?? string.Empty)),
                    new Header("failure", Encoding.UTF8.GetBytes(exception.Message)),
                ],
            },
            cancellationToken);
    }

    /// <summary>
    /// Сохраняет учёт попыток, не прерывая цикл публикации при ошибке записи.
    /// </summary>
    private async Task TryUpdateAsync(
        DbContext dbContext,
        Guid eventId,
        int attempts,
        DateTimeOffset? nextAttemptAt,
        DateTimeOffset? publishedAt,
        CancellationToken cancellationToken)
    {
        try
        {
            await dbContext
                .Set<OutboxMessage>()
                .Where(message => message.EventId == eventId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(message => message.Attempts, attempts)
                        .SetProperty(message => message.NextAttemptAt, nextAttemptAt)
                        .SetProperty(message => message.PublishedAt, publishedAt),
                    cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Не удалось сохранить состояние публикации события {EventId}. Повтор на следующем цикле.",
                eventId);
        }
    }
}
