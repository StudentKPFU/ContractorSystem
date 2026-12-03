namespace Contracts.Events;

/// <summary>
/// Имена топиков Kafka.
/// </summary>
/// <remarks>
/// Перечень и владельцы — <c>docs/events/catalog.md</c>. Ключ партиционирования
/// задаётся идентификатором агрегата, поэтому имена топиков живут в одном месте.
/// </remarks>
public static class Topics
{
    /// <summary>События инцидентов и обращений. Владелец — Incident Service.</summary>
    public const string IncidentEvents = "incident.events";

    /// <summary>Жизненный цикл нарядов и SLA. Владелец — Dispatch Service.</summary>
    public const string WorkOrderEvents = "work-order.events";

    /// <summary>Штрафы и счета. Владелец — Billing Service.</summary>
    public const string BillingEvents = "billing.events";

    /// <summary>Статусы файлов. Владелец — File Storage Service.</summary>
    public const string AttachmentEvents = "attachment.events";

    /// <summary>Статусы доставки уведомлений. Владелец — Notify Service.</summary>
    public const string NotificationEvents = "notification.events";

    /// <summary>Версии справочников. Владелец — NSI Service.</summary>
    public const string NsiCatalogEvents = "nsi.catalog.events";
}
