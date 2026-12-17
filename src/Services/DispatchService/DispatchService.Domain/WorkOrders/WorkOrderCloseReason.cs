namespace DispatchService.Domain.WorkOrders;

/// <summary>Причина окончательного закрытия наряда.</summary>
public enum WorkOrderCloseReason
{
    /// <summary>Работы выполнены и приняты диспетчером.</summary>
    Resolved,

    /// <summary>Закрыт при переназначении другому подрядчику.</summary>
    Reassigned,

    /// <summary>Отменён.</summary>
    Cancelled,
}
