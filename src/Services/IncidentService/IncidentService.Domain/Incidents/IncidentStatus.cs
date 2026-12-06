namespace IncidentService.Domain.Incidents;

/// <summary>Состояние инцидента.</summary>
public enum IncidentStatus
{
    /// <summary>Зарегистрирован, наряд ещё не назначен.</summary>
    Registered,

    /// <summary>Наряд назначен организации.</summary>
    Assigned,

    /// <summary>Работы выполняются.</summary>
    InProgress,

    /// <summary>Работы выполнены, результат проверен.</summary>
    Resolved,

    /// <summary>Ожидает решения жителя.</summary>
    AwaitingResident,

    /// <summary>Закрыт.</summary>
    Closed,

    /// <summary>Отменён.</summary>
    Cancelled,
}

/// <summary>Причина закрытия инцидента.</summary>
public enum IncidentCloseReason
{
    /// <summary>Житель подтвердил устранение.</summary>
    ResidentConfirmed,

    /// <summary>Окно подтверждения истекло без действий жителя.</summary>
    AutoTimeout,

    /// <summary>Решение администрации.</summary>
    AdminDecision,
}
