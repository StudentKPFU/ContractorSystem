namespace NotifyService.Infrastructure.Kafka;

/// <summary>Настройки чтения событий для рассылки SignalR-сигналов.</summary>
public sealed class NotifyKafkaOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "NotifyKafka";

    /// <summary>Адреса брокеров Kafka.</summary>
    public string BootstrapServers { get; set; } = "localhost:9092";

    /// <summary>Группа потребителя Notify.</summary>
    public string GroupId { get; set; } = "notify-consumer";

    /// <summary>Топики, из которых Notify читает события.</summary>
    public string[] Topics { get; set; } = [];
}
