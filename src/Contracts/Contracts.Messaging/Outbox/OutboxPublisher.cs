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
            try
            {
                await PublishAsync(message, cancellationToken);
                await MarkPublishedAsync(dbContext, message.EventId, now, cancellationToken);
                published++;
            }
            catch (Exception exception)
            {
                await HandleFailureAsync(dbContext, message, exception, now, cancellationToken);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return published;
    }

    private async Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        _producer ??= new ProducerBuilder<string, string>(new ProducerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            EnableIdempotence = true,
            Acks = Acks.All,
        }).Build();

        var topic = topicResolver.Resolve(message.EventType);

        await _producer.ProduceAsync(
            topic,
            new Message<string, string>
            {
                Key = message.AggregateId.ToString(),
                Value = message.Payload,
                Headers =
                [
                    new Header("eventId", message.EventId.ToByteArray()),
                    new Header("eventType", System.Text.Encoding.UTF8.GetBytes(message.EventType)),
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
        Exception exception,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var attempts = message.Attempts + 1;

        if (attempts >= _options.MaxAttempts)
        {
            logger.LogError(
                exception,
                "Событие {EventId} типа {EventType} не опубликовано за {Attempts} попыток. Отправка в DLQ.",
                message.EventId,
                message.EventType,
                attempts);

            await PublishToDeadLetterAsync(message, exception, cancellationToken);

            await dbContext
                .Set<OutboxMessage>()
                .Where(item => item.EventId == message.EventId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(item => item.Attempts, attempts)
                        .SetProperty(item => item.PublishedAt, now),
                    cancellationToken);

            return;
        }

        var delaySeconds = Math.Min(Math.Pow(2, attempts), _options.MaxRetryDelay.TotalSeconds);
        var nextAttemptAt = now.AddSeconds(delaySeconds);

        logger.LogWarning(
            exception,
            "Публикация события {EventId} типа {EventType} не удалась. Попытка {Attempts}, повтор в {NextAttemptAt}.",
            message.EventId,
            message.EventType,
            attempts,
            nextAttemptAt);

        await dbContext
            .Set<OutboxMessage>()
            .Where(item => item.EventId == message.EventId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.Attempts, attempts)
                    .SetProperty(item => item.NextAttemptAt, nextAttemptAt),
                cancellationToken);
    }

    private async Task PublishToDeadLetterAsync(
        OutboxMessage message,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (_producer is null)
        {
            return;
        }

        var topic = topicResolver.Resolve(message.EventType);

        await _producer.ProduceAsync(
            DeadLetterTopics.For(topic),
            new Message<string, string>
            {
                Key = message.AggregateId.ToString(),
                Value = message.Payload,
                Headers =
                [
                    new Header("eventId", message.EventId.ToByteArray()),
                    new Header("eventType", System.Text.Encoding.UTF8.GetBytes(message.EventType)),
                    new Header("failure", System.Text.Encoding.UTF8.GetBytes(exception.Message)),
                ],
            },
            cancellationToken);
    }
}
