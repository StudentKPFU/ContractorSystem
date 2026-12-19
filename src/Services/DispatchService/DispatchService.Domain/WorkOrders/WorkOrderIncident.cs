namespace DispatchService.Domain.WorkOrders;

/// <summary>
/// Связь наряда с инцидентом вместе со снимком полей инцидента.
/// </summary>
/// <remarks>
/// Инцидент живёт в базе Incident Service, поэтому хранится снимок полей на момент связи:
/// Dispatch не читает чужие таблицы и не зависит от их изменений.
/// </remarks>
public sealed class WorkOrderIncident
{
    private WorkOrderIncident()
    {
        // Для EF Core: материализация сущности из БД.
    }

    /// <summary>Идентификатор наряда.</summary>
    public Guid WorkOrderId { get; private set; }

    /// <summary>Идентификатор инцидента из Incident Service.</summary>
    public Guid IncidentId { get; private set; }

    /// <summary>Категория инцидента — снимок.</summary>
    public string IncidentCategory { get; private set; } = string.Empty;

    /// <summary>Широта инцидента — снимок.</summary>
    public double IncidentLatitude { get; private set; }

    /// <summary>Долгота инцидента — снимок.</summary>
    public double IncidentLongitude { get; private set; }

    /// <summary>Объект инцидента из NSI — снимок.</summary>
    public Guid? IncidentAssetId { get; private set; }

    /// <summary>Момент регистрации инцидента — снимок.</summary>
    public DateTimeOffset IncidentRegisteredAt { get; private set; }

    /// <summary>Адрес инцидента — снимок, необязателен.</summary>
    public string? IncidentAddressText { get; private set; }

    /// <summary>Тип связи: первый инцидент или дубликат.</summary>
    public WorkOrderIncidentLinkType LinkType { get; private set; }

    /// <summary>Кто создал связь.</summary>
    public WorkOrderIncidentLinkedBy LinkedBy { get; private set; }

    /// <summary>Причина связи, для ручной привязки и дубликатов.</summary>
    public string? LinkReason { get; private set; }

    /// <summary>Момент создания связи.</summary>
    public DateTimeOffset LinkedAt { get; private set; }

    /// <summary>
    /// Связывает наряд с первым (не дублирующим) инцидентом.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="incidentId">Идентификатор инцидента.</param>
    /// <param name="incidentCategory">Категория инцидента.</param>
    /// <param name="incidentLatitude">Широта инцидента.</param>
    /// <param name="incidentLongitude">Долгота инцидента.</param>
    /// <param name="incidentAssetId">Объект инцидента, необязателен.</param>
    /// <param name="incidentRegisteredAt">Момент регистрации инцидента.</param>
    /// <param name="now">Момент создания связи.</param>
    /// <param name="incidentAddressText">Адрес инцидента, необязателен.</param>
    /// <returns>Связь типа <see cref="WorkOrderIncidentLinkType.Primary"/>.</returns>
    /// <exception cref="ArgumentException">Нарушен инвариант связи.</exception>
    public static WorkOrderIncident LinkPrimary(
        Guid workOrderId,
        Guid incidentId,
        string incidentCategory,
        double incidentLatitude,
        double incidentLongitude,
        Guid? incidentAssetId,
        DateTimeOffset incidentRegisteredAt,
        DateTimeOffset now,
        string? incidentAddressText = null)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(workOrderId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(incidentId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(incidentCategory);

        return new WorkOrderIncident
        {
            WorkOrderId = workOrderId,
            IncidentId = incidentId,
            IncidentCategory = incidentCategory,
            IncidentLatitude = incidentLatitude,
            IncidentLongitude = incidentLongitude,
            IncidentAssetId = incidentAssetId,
            IncidentRegisteredAt = incidentRegisteredAt,
            IncidentAddressText = NormalizeAddressText(incidentAddressText),
            LinkType = WorkOrderIncidentLinkType.Primary,
            LinkedBy = WorkOrderIncidentLinkedBy.System,
            LinkReason = null,
            LinkedAt = now,
        };
    }

    /// <summary>
    /// Привязывает к существующему наряду инцидент, признанный дубликатом.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="incidentId">Идентификатор дублирующего инцидента.</param>
    /// <param name="incidentCategory">Категория инцидента.</param>
    /// <param name="incidentLatitude">Широта инцидента.</param>
    /// <param name="incidentLongitude">Долгота инцидента.</param>
    /// <param name="incidentAssetId">Объект инцидента, необязателен.</param>
    /// <param name="incidentRegisteredAt">Момент регистрации инцидента.</param>
    /// <param name="reason">Причина совпадения по правилам дубликатов.</param>
    /// <param name="now">Момент создания связи.</param>
    /// <param name="incidentAddressText">Адрес инцидента, необязателен.</param>
    /// <returns>Связь типа <see cref="WorkOrderIncidentLinkType.Duplicate"/>.</returns>
    /// <exception cref="ArgumentException">Нарушен инвариант связи.</exception>
    public static WorkOrderIncident LinkDuplicate(
        Guid workOrderId,
        Guid incidentId,
        string incidentCategory,
        double incidentLatitude,
        double incidentLongitude,
        Guid? incidentAssetId,
        DateTimeOffset incidentRegisteredAt,
        string reason,
        DateTimeOffset now,
        string? incidentAddressText = null)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(workOrderId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(incidentId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(incidentCategory);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        return new WorkOrderIncident
        {
            WorkOrderId = workOrderId,
            IncidentId = incidentId,
            IncidentCategory = incidentCategory,
            IncidentLatitude = incidentLatitude,
            IncidentLongitude = incidentLongitude,
            IncidentAssetId = incidentAssetId,
            IncidentRegisteredAt = incidentRegisteredAt,
            IncidentAddressText = NormalizeAddressText(incidentAddressText),
            LinkType = WorkOrderIncidentLinkType.Duplicate,
            LinkedBy = WorkOrderIncidentLinkedBy.System,
            LinkReason = reason.Trim(),
            LinkedAt = now,
        };
    }

    private static string? NormalizeAddressText(string? addressText)
    {
        if (string.IsNullOrWhiteSpace(addressText))
        {
            return null;
        }

        var normalized = addressText.Trim();
        return normalized.Length > 500 ? normalized[..500] : normalized;
    }
}
