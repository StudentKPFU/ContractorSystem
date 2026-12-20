namespace Contracts.Events;

/// <summary>
/// Имена событий из каталога.
/// </summary>
/// <remarks>
/// Константы добавляются по мере появления контракта события, чтобы имя в конверте
/// не расходилось с <c>docs/events/catalog.md</c>. Контракт события ссылается сюда
/// через <see cref="IEventContract"/>.
/// </remarks>
public static class EventTypeNames
{
    /// <summary>Инцидент зарегистрирован.</summary>
    public const string IncidentCreated = "IncidentCreated";

    /// <summary>Житель выразил решение по результату работ.</summary>
    public const string ResidentDecisionReceived = "ResidentDecisionReceived";

    /// <summary>Инцидент закрыт.</summary>
    public const string IncidentClosed = "IncidentClosed";

    /// <summary>Наряд назначен ответственной организации.</summary>
    public const string WorkOrderAssigned = "WorkOrderAssigned";

    /// <summary>Организация приняла наряд.</summary>
    public const string WorkOrderAccepted = "WorkOrderAccepted";

    /// <summary>Организация отклонила наряд.</summary>
    public const string WorkOrderRejectedByContractor = "WorkOrderRejectedByContractor";

    /// <summary>Наряд назначен одному исполнителю.</summary>
    public const string WorkOrderAssignedToWorker = "WorkOrderAssignedToWorker";

    /// <summary>Наряд назначен части бригады с главным.</summary>
    public const string WorkOrderAssignedToTeamMembers = "WorkOrderAssignedToTeamMembers";

    /// <summary>Наряд назначен всей бригаде.</summary>
    public const string WorkOrderAssignedToWholeCrew = "WorkOrderAssignedToWholeCrew";

    /// <summary>Диспетчер изменил состав исполнителей наряда.</summary>
    public const string WorkOrderWorkersReassigned = "WorkOrderWorkersReassigned";

    /// <summary>Работы по наряду начаты.</summary>
    public const string WorkStarted = "WorkStarted";

    /// <summary>Отправлен отчёт о выполнении работ.</summary>
    public const string WorkCompletionSubmitted = "WorkCompletionSubmitted";

    /// <summary>Отчёт о выполнении отклонён диспетчером.</summary>
    public const string WorkCompletionRejected = "WorkCompletionRejected";

    /// <summary>Наряд закрыт.</summary>
    public const string WorkOrderClosed = "WorkOrderClosed";

    /// <summary>Наряд передан на ручной разбор мэрии.</summary>
    public const string ManualReviewOpened = "ManualReviewOpened";

    /// <summary>Мэрия приняла решение по ручному разбору.</summary>
    public const string ManualReviewDecisionRecorded = "ManualReviewDecisionRecorded";

    /// <summary>Зафиксировано нарушение SLA.</summary>
    public const string SlaViolationDetected = "SlaViolationDetected";

    /// <summary>Опубликована новая версия справочника NSI.</summary>
    public const string CatalogVersionPublished = "CatalogVersionPublished";

    /// <summary>Файл загружен и подтверждён.</summary>
    public const string AttachmentUploaded = "AttachmentUploaded";
}
