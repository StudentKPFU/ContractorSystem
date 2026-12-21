namespace IncidentService.Application.Reports;

/// <summary>Ответ языковой модели: код категории и пояснение без проверки по проекции.</summary>
/// <param name="CategoryCode">Код категории из переданного списка; может отсутствовать.</param>
/// <param name="Reason">Пояснение модели; требует нормализации.</param>
public sealed record ReportCategoryAdvice(string? CategoryCode, string? Reason);
