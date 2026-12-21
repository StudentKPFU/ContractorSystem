using IncidentService.Application.Catalog;

namespace IncidentService.Application.Reports;

/// <summary>Советует категорию обращения по тексту и списку активных категорий.</summary>
/// <remarks>
/// Реализация обращается к внешней языковой модели. Ответ считается недоверенным и проверяется
/// вызывающим сценарием; наличие подходящей категории не гарантируется.
/// </remarks>
public interface IReportCategoryAdvisor
{
    /// <summary>Запрашивает одну наиболее подходящую категорию из переданного списка.</summary>
    /// <param name="description">Описание проблемы.</param>
    /// <param name="assetKindCode">Выбранный вид объекта, необязателен.</param>
    /// <param name="categories">Активные категории NSI.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Совет модели или <c>null</c>, если подходящей категории нет.</returns>
    /// <exception cref="ReportCategorySuggestionUnavailableException">Модель недоступна или ответ непригоден.</exception>
    Task<ReportCategoryAdvice?> AdviseAsync(
        string description,
        string? assetKindCode,
        IReadOnlyList<CategoryOption> categories,
        CancellationToken cancellationToken);
}
