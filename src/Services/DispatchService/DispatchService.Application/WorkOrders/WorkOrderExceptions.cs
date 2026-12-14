namespace DispatchService.Application.WorkOrders;

/// <summary>Наряд не найден.</summary>
/// <param name="workOrderId">Идентификатор наряда.</param>
public sealed class WorkOrderNotFoundException(Guid workOrderId)
    : Exception($"Наряд {workOrderId} не найден.")
{
    /// <summary>Идентификатор наряда.</summary>
    public Guid WorkOrderId { get; } = workOrderId;
}

/// <summary>Наряд принадлежит другой организации.</summary>
/// <param name="workOrderId">Идентификатор наряда.</param>
public sealed class WorkOrderAccessDeniedException(Guid workOrderId)
    : Exception($"Наряд {workOrderId} принадлежит другой организации.")
{
    /// <summary>Идентификатор наряда.</summary>
    public Guid WorkOrderId { get; } = workOrderId;
}
