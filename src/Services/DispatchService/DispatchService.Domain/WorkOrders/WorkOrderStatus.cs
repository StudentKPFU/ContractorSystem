namespace DispatchService.Domain.WorkOrders;

/// <summary>Состояние наряда.</summary>
public enum WorkOrderStatus
{
    /// <summary>Назначен организации, ждёт решения.</summary>
    Assigned,

    /// <summary>Организация приняла наряд.</summary>
    Accepted,

    /// <summary>Работы выполняются.</summary>
    InProgress,

    /// <summary>Отчёт отправлен, ждёт проверки диспетчером.</summary>
    CompletionReview,

    /// <summary>Результат проверен и принят.</summary>
    Resolved,

    /// <summary>Наряд закрыт.</summary>
    Closed,

    /// <summary>Организация отказалась, нужен ручной разбор.</summary>
    RejectedByContractor,

    /// <summary>Передан на ручной разбор мэрии.</summary>
    ManualReview,
}
