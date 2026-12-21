namespace IncidentService.Application.Reports;

/// <summary>Подбирает одну категорию обращения по описанию.</summary>
public interface IReportCategorySuggestionHandler
{
    /// <summary>Возвращает подсказку категории или <c>null</c>, если модель её не предложила.</summary>
    /// <param name="query">Описание проблемы и необязательный вид объекта.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Подсказка с каноническими данными категории из проекции либо <c>null</c>.</returns>
    /// <exception cref="ReportCategorySuggestionUnavailableException">Подсказка отключена, не настроена или недоступна.</exception>
    Task<ReportCategorySuggestion?> HandleAsync(
        SuggestReportCategoryQuery query,
        CancellationToken cancellationToken);
}
