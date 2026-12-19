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
}
