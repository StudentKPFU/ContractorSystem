namespace Contracts.Messaging.Outbox;

/// <summary>
/// Типы агрегатов, к которым относятся события.
/// </summary>
/// <remarks>
/// Значение попадает в <see cref="OutboxMessage.AggregateType"/>, поэтому задаётся константами:
/// опечатка создала бы неявно новый тип. Перечень — ADR-019.
/// </remarks>
public static class AggregateTypes
{
    /// <summary>Инцидент.</summary>
    public const string Incident = "Incident";

    /// <summary>Обращение жителя. Ключ партиции — <c>reportId</c>.</summary>
    public const string Report = "Report";

    /// <summary>Наряд на устранение.</summary>
    public const string WorkOrder = "WorkOrder";

    /// <summary>Штраф.</summary>
    public const string Penalty = "Penalty";

    /// <summary>Счёт по штрафам.</summary>
    public const string Invoice = "Invoice";

    /// <summary>Вложение.</summary>
    public const string Attachment = "Attachment";

    /// <summary>Уведомление.</summary>
    public const string Notification = "Notification";

    /// <summary>
    /// Справочник NSI. Ключ партиции — имя справочника (<c>scope</c>: <c>Cities</c>,
    /// <c>Facilities</c> и т. д.), поэтому агрегатом считается справочник, а не версия каталога.
    /// </summary>
    public const string CatalogScope = "CatalogScope";
}
