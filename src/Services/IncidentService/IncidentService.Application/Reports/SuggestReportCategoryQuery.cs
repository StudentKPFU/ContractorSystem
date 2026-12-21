namespace IncidentService.Application.Reports;

/// <summary>Запрос подсказки категории по описанию обращения.</summary>
/// <param name="Description">Описание проблемы.</param>
/// <param name="AssetKindCode">Выбранный жителем вид объекта, необязателен.</param>
public sealed record SuggestReportCategoryQuery(string Description, string? AssetKindCode);
