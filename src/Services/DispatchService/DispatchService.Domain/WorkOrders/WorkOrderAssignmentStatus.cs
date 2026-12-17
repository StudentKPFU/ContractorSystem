namespace DispatchService.Domain.WorkOrders;

/// <summary>Состояние назначения исполнителей.</summary>
public enum WorkOrderAssignmentStatus
{
    /// <summary>Назначение активно.</summary>
    Assigned,

    /// <summary>Работы по назначению завершены.</summary>
    Completed,

    /// <summary>Назначение заменено более поздним.</summary>
    Superseded,

    /// <summary>Назначение отменено.</summary>
    Cancelled,
}
