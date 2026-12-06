namespace Contracts.Messaging.Outbox;

/// <summary>
/// Настройки публикатора Outbox.
/// </summary>
/// <remarks>
/// Параметры подключения к Kafka живут в общей секции <c>Kafka</c> (<see cref="Kafka.KafkaOptions"/>):
/// публикатор и потребитель не должны смотреть в разные кластеры.
/// </remarks>
public sealed class OutboxPublisherOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "OutboxPublisher";

    /// <summary>Пауза между циклами публикации.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>Сколько записей забирать за один цикл.</summary>
    public int BatchSize { get; set; } = 100;

    /// <summary>После какого числа неудачных попыток событие уходит в DLQ.</summary>
    public int MaxAttempts { get; set; } = 5;

    /// <summary>Предельная задержка повтора: рост <c>2^n</c> секунд ограничен этим значением.</summary>
    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromSeconds(3);
}
