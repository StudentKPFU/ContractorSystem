namespace DispatchService.Domain.WorkOrders;

/// <summary>Причина остановки интервала SLA.</summary>
public enum SlaStopReason
{
    /// <summary>Наряд передан в ручной разбор мэрии.</summary>
    ManualReview,

    /// <summary>Результат работ принят, наряд переведён в Resolved.</summary>
    Resolved,

    /// <summary>Наряд окончательно закрыт.</summary>
    WorkOrderClosed,

    /// <summary>Наряд переназначен другой организации.</summary>
    Reassigned,
}
