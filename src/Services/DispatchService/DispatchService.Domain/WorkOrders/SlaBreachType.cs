namespace DispatchService.Domain.WorkOrders;

/// <summary>Тип нарушения SLA.</summary>
public enum SlaBreachType
{
    /// <summary>Пропущен срок реакции на назначенный наряд.</summary>
    Reaction,

    /// <summary>Пропущен срок устранения.</summary>
    Resolution,
}
