namespace IncidentService.Application.Reports;

/// <summary>Подсказка активной категории обращения.</summary>
/// <param name="CategoryCode">Канонический код категории из локальной проекции NSI.</param>
/// <param name="CategoryName">Название категории из локальной проекции NSI.</param>
/// <param name="Reason">Короткое пояснение, не более 150 символов.</param>
public sealed record ReportCategorySuggestion(string CategoryCode, string CategoryName, string Reason);
