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

/// <summary>Переход состояния наряда недопустим.</summary>
/// <param name="message">Описание конфликта.</param>
public sealed class WorkOrderStateConflictException(string message) : Exception(message);

/// <summary>Некорректные данные команды наряда.</summary>
/// <param name="message">Описание ошибки.</param>
public sealed class WorkOrderValidationException(string message) : Exception(message);
