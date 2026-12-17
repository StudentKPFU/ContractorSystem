namespace DispatchService.Domain.WorkOrders;

/// <summary>Состояние отчёта о выполнении работ.</summary>
public enum WorkCompletionStatus
{
    /// <summary>Отчёт отправлен и ожидает проверки диспетчером.</summary>
    Submitted,

    /// <summary>Результат работ принят.</summary>
    Accepted,

    /// <summary>Отчёт отклонён, работы можно продолжить.</summary>
    Rejected,
}
