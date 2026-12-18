namespace AuditService.Infrastructure.Kafka;

/// <summary>Настройки чтения бизнес-топиков Audit Service.</summary>
public sealed class AuditKafkaOptions
{
    public const string SectionName = "AuditKafka";

    public string BootstrapServers { get; set; } = "localhost:9092";

    public string GroupId { get; set; } = "audit";

    public string[] Topics { get; set; } =
    [
        "incident.events",
        "work-order.events",
        "billing.events",
        "attachment.events",
        "notification.events",
        "nsi.catalog.events",
    ];
}
