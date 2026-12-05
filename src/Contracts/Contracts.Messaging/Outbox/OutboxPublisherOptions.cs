namespace Contracts.Messaging.Outbox;

/// <summary>
/// Настройки публикатора Outbox.
/// </summary>
public sealed class OutboxPublisherOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "OutboxPublisher";

    /// <summary>Адреса брокеров Kafka.</summary>
    public string BootstrapServers { get; set; } = "localhost:9092";

    /// <summary>Пауза между циклами публикации.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>Сколько записей забирать за один цикл.</summary>
    public int BatchSize { get; set; } = 100;

    /// <summary>После какого числа неудачных попыток событие уходит в DLQ.</summary>
    public int MaxAttempts { get; set; } = 5;

    /// <summary>Предельная задержка повтора: рост <c>2^n</c> секунд ограничен этим значением.</summary>
    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Сколько ждать подтверждения отправки одного сообщения. Ограничивает время, на которое
    /// зависший брокер может задержать цикл публикации: по умолчанию у клиента Kafka это 300 секунд,
    /// что останавливает публикацию всех остальных событий.
    /// </summary>
    public TimeSpan MessageTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Таймаут отдельного запроса к брокеру. Должен быть меньше <see cref="MessageTimeout"/>:
    /// клиент Kafka требует, чтобы общий таймаут сообщения был не меньше суммы задержки и таймаута запроса.
    /// </summary>
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(5);
}
