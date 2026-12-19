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
}
