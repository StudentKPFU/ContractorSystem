namespace DispatchService.Domain.Reviews;

/// <summary>Решение мэрии по ручному разбору.</summary>
public enum ManualReviewDecision
{
    /// <summary>Вернуть наряд исходной организации с новым интервалом SLA.</summary>
    Rework,

    /// <summary>Подтвердить исходное выполнение и закрыть инциденты.</summary>
    ConfirmCompletion,

    /// <summary>Закрыть текущий наряд и создать новый другой организации.</summary>
    ReassignContractor,

    /// <summary>Отменить инциденты без создания нового наряда.</summary>
    CancelIncident,
}
