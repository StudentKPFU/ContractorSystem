namespace DispatchService.Domain.WorkOrders;

/// <summary>Тип связи инцидента с нарядом.</summary>
public enum WorkOrderIncidentLinkType
{
    /// <summary>Первый инцидент наряда.</summary>
    Primary,

    /// <summary>Дубликат, привязанный к существующему наряду.</summary>
    Duplicate,
}

/// <summary>Кто создал связь инцидента с нарядом.</summary>
public enum WorkOrderIncidentLinkedBy
{
    /// <summary>Создано автоматически при маршрутизации.</summary>
    System,

    /// <summary>Привязано диспетчером.</summary>
    Dispatcher,

    /// <summary>Привязано администрацией.</summary>
    Admin,
}
