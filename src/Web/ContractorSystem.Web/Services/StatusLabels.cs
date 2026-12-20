using MudBlazor;

namespace ContractorSystem.Web.Services;

/// <summary>
/// Русские подписи и цвета статусов для интерфейса.
/// </summary>
public static class StatusLabels
{
    /// <summary>Подпись статуса инцидента.</summary>
    /// <param name="status">Значение статуса из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string Incident(string status) => status switch
    {
        "Registered" => "Зарегистрирован",
        "Assigned" => "Наряд назначен",
        "InProgress" => "В работе",
        "Resolved" => "Выполнен",
        "AwaitingResident" => "Ждёт решения жителя",
        "Closed" => "Закрыт",
        "Cancelled" => "Отменён",
        _ => status,
    };

    /// <summary>Цвет статуса инцидента для бейджа.</summary>
    /// <param name="status">Значение статуса из API.</param>
    /// <returns>Цвет MudBlazor.</returns>
    public static Color IncidentColor(string status) => status switch
    {
        "Registered" => Color.Info,
        "Assigned" => Color.Primary,
        "InProgress" => Color.Warning,
        "Resolved" => Color.Success,
        "AwaitingResident" => Color.Warning,
        "Closed" => Color.Success,
        "Cancelled" => Color.Error,
        _ => Color.Default,
    };

    /// <summary>Подпись статуса обращения.</summary>
    /// <param name="status">Значение статуса из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string Report(string status) => status switch
    {
        "Pending" => "На проверке",
        "Validated" => "Принято",
        "Rejected" => "Отклонено",
        _ => status,
    };

    /// <summary>Подпись причины закрытия инцидента.</summary>
    /// <param name="reason">Значение причины из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string IncidentCloseReason(string? reason) => reason switch
    {
        "ResidentConfirmed" => "Житель подтвердил устранение",
        "AutoTimeout" => "Окно подтверждения истекло",
        "AdminDecision" => "Решение администрации",
        _ => reason ?? "—",
    };

    /// <summary>Подпись состояния окна подтверждения.</summary>
    /// <param name="status">Значение статуса окна из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string ComplaintWindow(string status) => status switch
    {
        "Open" => "Ожидает решения",
        "Confirmed" => "Подтверждено",
        "Rejected" => "Заявлена претензия",
        "Expired" => "Истекло",
        _ => status,
    };

    /// <summary>Цвет состояния окна подтверждения для бейджа.</summary>
    /// <param name="status">Значение статуса окна из API.</param>
    /// <returns>Цвет MudBlazor.</returns>
    public static Color ComplaintWindowColor(string status) => status switch
    {
        "Open" => Color.Warning,
        "Confirmed" => Color.Success,
        "Rejected" => Color.Error,
        "Expired" => Color.Default,
        _ => Color.Default,
    };

    /// <summary>Подпись решения жителя.</summary>
    /// <param name="decision">Значение решения из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string ResidentDecision(string decision) => decision switch
    {
        "Confirmed" => "Устранение подтверждено",
        "Rejected" => "Заявлена претензия",
        _ => decision,
    };

    /// <summary>Подпись статуса наряда.</summary>
    /// <param name="status">Значение статуса из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string WorkOrder(string status) => status switch
    {
        "Assigned" => "Назначен организации",
        "Accepted" => "Принят организацией",
        "InProgress" => "В работе",
        "CompletionReview" => "Проверка отчёта",
        "Resolved" => "Устранён",
        "Closed" => "Закрыт",
        "ManualReview" => "Ручной разбор",
        _ => status,
    };

    /// <summary>Цвет статуса наряда для бейджа.</summary>
    /// <param name="status">Значение статуса из API.</param>
    /// <returns>Цвет MudBlazor.</returns>
    public static Color WorkOrderColor(string status) => status switch
    {
        "Assigned" => Color.Warning,
        "Accepted" => Color.Primary,
        "InProgress" => Color.Info,
        "CompletionReview" => Color.Warning,
        "Resolved" => Color.Success,
        "Closed" => Color.Success,
        "ManualReview" => Color.Error,
        _ => Color.Default,
    };

    /// <summary>Подпись причины закрытия наряда.</summary>
    /// <param name="reason">Значение причины из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string WorkOrderCloseReason(string? reason) => reason switch
    {
        "Resolved" => "Работы выполнены и приняты",
        "Reassigned" => "Переназначен другому подрядчику",
        "Cancelled" => "Отменён",
        _ => reason ?? "—",
    };

    /// <summary>Подпись состояния назначения.</summary>
    /// <param name="status">Значение состояния из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string AssignmentStatus(string status) => status switch
    {
        "Assigned" => "Активно",
        "Completed" => "Завершено",
        "Superseded" => "Заменено",
        "Cancelled" => "Отменено",
        _ => status,
    };

    /// <summary>Подпись способа назначения.</summary>
    /// <param name="kind">Значение способа из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string AssignmentKind(string kind) => kind switch
    {
        "Worker" => "Один исполнитель",
        "TeamMembers" => "Часть бригады",
        "WholeCrew" => "Вся бригада",
        _ => kind,
    };

    /// <summary>Подпись роли исполнителя в назначении.</summary>
    /// <param name="role">Значение роли из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string WorkerRole(string role) => role switch
    {
        "Worker" => "Исполнитель",
        "LeadWorker" => "Главный",
        "Foreman" => "Бригадир",
        _ => role,
    };

    /// <summary>Подпись состояния отчёта о выполнении.</summary>
    /// <param name="status">Значение состояния из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string Completion(string status) => status switch
    {
        "Submitted" => "На проверке",
        "Accepted" => "Принят",
        "Rejected" => "Отклонён",
        _ => status,
    };

    /// <summary>Цвет состояния отчёта о выполнении.</summary>
    /// <param name="status">Значение состояния из API.</param>
    /// <returns>Цвет MudBlazor.</returns>
    public static Color CompletionColor(string status) => status switch
    {
        "Submitted" => Color.Warning,
        "Accepted" => Color.Success,
        "Rejected" => Color.Error,
        _ => Color.Default,
    };

    /// <summary>Подпись причины остановки SLA.</summary>
    /// <param name="reason">Значение причины из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string SlaStopReason(string? reason) => reason switch
    {
        "ManualReview" => "Ручной разбор",
        "Resolved" => "Результат работ принят",
        "WorkOrderClosed" => "Наряд закрыт",
        "Reassigned" => "Переназначен",
        _ => reason ?? "—",
    };

    /// <summary>Подпись области очереди нарядов.</summary>
    /// <param name="scope">Значение области из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string WorkOrderScope(string scope) => scope switch
    {
        "active" => "Активные",
        "acceptance" => "Требуют принятия",
        "history" => "История",
        "all" => "Все",
        _ => scope,
    };

    /// <summary>Подпись вида ручного разбора.</summary>
    /// <param name="kind">Значение вида из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string ManualReviewKind(string kind) => kind switch
    {
        "ContractorRejected" => "Отказ подрядчика",
        "ResidentDispute" => "Спор с жителем",
        "Other" => "Прочее",
        _ => kind,
    };

    /// <summary>Цвет вида ручного разбора.</summary>
    /// <param name="kind">Значение вида из API.</param>
    /// <returns>Цвет MudBlazor.</returns>
    public static Color ManualReviewKindColor(string kind) => kind switch
    {
        "ContractorRejected" => Color.Warning,
        "ResidentDispute" => Color.Error,
        "Other" => Color.Info,
        _ => Color.Default,
    };

    /// <summary>Подпись состояния ручного разбора.</summary>
    /// <param name="status">Значение состояния из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string ManualReviewStatus(string status) => status switch
    {
        "Open" => "Ожидает решения",
        "Decided" => "Решение принято",
        _ => status,
    };

    /// <summary>Цвет состояния ручного разбора.</summary>
    /// <param name="status">Значение состояния из API.</param>
    /// <returns>Цвет MudBlazor.</returns>
    public static Color ManualReviewStatusColor(string status) => status switch
    {
        "Open" => Color.Warning,
        "Decided" => Color.Success,
        _ => Color.Default,
    };

    /// <summary>Подпись решения мэрии по ручному разбору.</summary>
    /// <param name="decision">Значение решения из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string ManualReviewDecision(string decision) => decision switch
    {
        "Rework" => "Вернуть на доработку",
        "ConfirmCompletion" => "Подтвердить выполнение",
        "ReassignContractor" => "Переназначить другому подрядчику",
        "CancelIncident" => "Отменить инцидент",
        _ => decision,
    };

    /// <summary>Подпись роли исполнителя в задаче.</summary>
    /// <param name="role">Значение роли из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string MyRole(string? role) => role switch
    {
        "Worker" => "Исполнитель",
        "LeadWorker" => "Главный",
        "Foreman" => "Бригадир",
        _ => role ?? "—",
    };

    /// <summary>Подпись фильтра состояния назначения.</summary>
    /// <param name="state">Значение фильтра из API.</param>
    /// <returns>Текст для пользователя.</returns>
    public static string AssignmentFilter(string? state) => state switch
    {
        "Unassigned" => "Без назначения",
        "Assigned" => "Назначено",
        "Completed" => "Завершено",
        _ => "Любое",
    };
}
