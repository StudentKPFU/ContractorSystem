namespace DispatchService.Domain.WorkOrders;

/// <summary>Причина окончательного закрытия наряда.</summary>
public enum WorkOrderCloseReason
{
    /// <summary>Результат подтверждён, наряд закрыт.</summary>
    ResolvedAndConfirmed,

    /// <summary>Закрыт решением администрации.</summary>
    AdminDecision,

    /// <summary>Закрыт при переназначении другому подрядчику.</summary>
    Reassigned,

    /// <summary>Отменён.</summary>
    Cancelled,
}
