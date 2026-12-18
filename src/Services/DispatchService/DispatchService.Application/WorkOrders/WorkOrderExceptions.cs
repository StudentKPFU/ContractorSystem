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

/// <summary>Сотрудник не входит в активное назначение наряда.</summary>
/// <param name="workOrderId">Идентификатор наряда.</param>
/// <param name="actorId">Идентификатор сотрудника.</param>
public sealed class WorkOrderActorNotAssignedException(Guid workOrderId, Guid actorId)
    : Exception($"Сотрудник {actorId} не назначен на наряд {workOrderId}.")
{
    /// <summary>Идентификатор наряда.</summary>
    public Guid WorkOrderId { get; } = workOrderId;
}

/// <summary>Сотрудник не может отправить отчёт по этому назначению.</summary>
/// <param name="workOrderId">Идентификатор наряда.</param>
/// <param name="actorId">Идентификатор сотрудника.</param>
public sealed class WorkOrderCompletionNotAllowedException(Guid workOrderId, Guid actorId)
    : Exception($"Сотрудник {actorId} не может отправить отчёт по наряду {workOrderId}.")
{
    /// <summary>Идентификатор наряда.</summary>
    public Guid WorkOrderId { get; } = workOrderId;
}

/// <summary>Отчёт о выполнении не найден у наряда.</summary>
/// <param name="workOrderId">Идентификатор наряда.</param>
/// <param name="completionId">Идентификатор отчёта.</param>
public sealed class WorkOrderCompletionNotFoundException(Guid workOrderId, Guid completionId)
    : Exception($"Отчёт {completionId} у наряда {workOrderId} не найден.")
{
    /// <summary>Идентификатор наряда.</summary>
    public Guid WorkOrderId { get; } = workOrderId;

    /// <summary>Идентификатор отчёта.</summary>
    public Guid CompletionId { get; } = completionId;
}

/// <summary>Переход состояния наряда недопустим.</summary>
/// <param name="message">Описание конфликта.</param>
public sealed class WorkOrderStateConflictException(string message) : Exception(message);

/// <summary>Некорректные данные команды наряда.</summary>
/// <param name="message">Описание ошибки.</param>
public sealed class WorkOrderValidationException(string message) : Exception(message);
