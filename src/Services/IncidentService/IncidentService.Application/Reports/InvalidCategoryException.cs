namespace IncidentService.Application.Reports;

/// <summary>
/// Категория обращения отсутствует в справочнике или выведена из использования.
/// </summary>
/// <remarks>
/// Отдельный тип, чтобы контроллер отдал клиенту 400 с понятным текстом, а не 500:
/// проверка выполняется по локальной проекции категорий NSI.
/// </remarks>
/// <remarks>Создаёт исключение для указанной категории.</remarks>
/// <param name="categoryCode">Код категории, который не прошёл проверку.</param>
public sealed class InvalidCategoryException(string categoryCode) : Exception($"Категория '{categoryCode}' отсутствует в справочнике или неактивна.")
{

    /// <summary>Код категории, который не прошёл проверку.</summary>
    public string CategoryCode { get; } = categoryCode;
}
