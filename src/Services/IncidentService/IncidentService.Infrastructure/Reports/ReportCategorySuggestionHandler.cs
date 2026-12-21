using System.Globalization;
using System.Text;
using IncidentService.Application.Catalog;
using IncidentService.Application.Reports;
using IncidentService.Infrastructure.Ai;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IncidentService.Infrastructure.Reports;

/// <summary>
/// Получает одну подсказку категории у внешней модели и проверяет её по активной проекции NSI.
/// </summary>
/// <param name="categoryCatalog">Локальная проекция категорий NSI.</param>
/// <param name="advisor">Советчик языковой модели.</param>
/// <param name="options">Настройки AI-подсказки.</param>
/// <param name="logger">Журнал технических отклонений ответа модели.</param>
public sealed class ReportCategorySuggestionHandler(
    ICategoryCatalog categoryCatalog,
    IReportCategoryAdvisor advisor,
    IOptions<CategorySuggestionOptions> options,
    ILogger<ReportCategorySuggestionHandler> logger) : IReportCategorySuggestionHandler
{
    /// <inheritdoc />
    public async Task<ReportCategorySuggestion?> HandleAsync(
        SuggestReportCategoryQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!options.Value.Enabled)
        {
            throw new ReportCategorySuggestionUnavailableException("Подсказка категории отключена в конфигурации.");
        }

        var categories = await categoryCatalog.GetActiveAsync(cancellationToken);

        if (categories.Count == 0)
        {
            throw new ReportCategorySuggestionUnavailableException("Нет активных категорий для подсказки.");
        }

        var advice = await advisor.AdviseAsync(
            query.Description.Trim(),
            string.IsNullOrWhiteSpace(query.AssetKindCode) ? null : query.AssetKindCode.Trim(),
            categories,
            cancellationToken);

        if (advice is null || string.IsNullOrWhiteSpace(advice.CategoryCode))
        {
            return null;
        }

        // Модель могла вернуть код в другом регистре или с пробелами. Наружу отдаём
        // только канонический код и название из активной проекции.
        var category = categories.FirstOrDefault(
            item => string.Equals(
                item.Code,
                advice.CategoryCode.Trim(),
                StringComparison.OrdinalIgnoreCase));

        if (category is null)
        {
            logger.LogWarning("Ответ модели содержит категорию, отсутствующую в активной проекции NSI.");
            return null;
        }

        var reason = NormalizeReason(advice.Reason);

        if (reason.Length == 0)
        {
            logger.LogWarning("Ответ модели содержит категорию без пригодного пояснения.");
            return null;
        }

        return new ReportCategorySuggestion(category.Code, category.Name, reason);
    }

    private static string NormalizeReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return string.Empty;
        }

        var normalized = new StringBuilder(reason.Length);
        var hasPendingSpace = false;

        foreach (var character in reason.Trim())
        {
            if (char.IsWhiteSpace(character) || char.IsControl(character))
            {
                hasPendingSpace = normalized.Length > 0;
                continue;
            }

            if (hasPendingSpace)
            {
                normalized.Append(' ');
                hasPendingSpace = false;
            }

            normalized.Append(character);
        }

        var text = normalized.ToString();

        if (text.Length <= ReportCategorySuggestionRules.MaxReasonLength)
        {
            return text;
        }

        // Обрезаем по границам пользовательских символов, чтобы не разорвать эмодзи
        // или составной символ, и оставляем место под многоточие.
        var truncated = new StringBuilder(ReportCategorySuggestionRules.MaxReasonLength);
        var elements = StringInfo.GetTextElementEnumerator(text);
        var contentLimit = ReportCategorySuggestionRules.MaxReasonLength - 1;

        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();
            if (truncated.Length + element.Length > contentLimit)
            {
                break;
            }

            truncated.Append(element);
        }

        return truncated.ToString().TrimEnd() + "…";
    }
}
