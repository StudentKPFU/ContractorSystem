namespace Contracts.Messaging.Kafka;

/// <summary>
/// Общие настройки подключения к Kafka для публикатора и потребителя.
/// </summary>
/// <remarks>
/// Одна секция конфигурации на сервис: если адрес задан отдельно для публикатора и для потребителя,
/// ошибка в одном из них приводит к тому, что события пишутся в один кластер, а читаются из другого.
/// Такая ошибка не проявляется немедленно — просто «события не доходят».
/// </remarks>
public sealed class KafkaOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "Kafka";

    /// <summary>Точка входа для знакомства с кластером: <c>host:port</c>, несколько — через запятую.</summary>
    public string BootstrapServers { get; set; } = "localhost:9092";

    /// <summary>Сколько ждать подтверждения отправки одного сообщения.</summary>
    public TimeSpan MessageTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Таймаут отдельного запроса к брокеру. Должен быть меньше <see cref="MessageTimeout"/>.</summary>
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(5);
}
