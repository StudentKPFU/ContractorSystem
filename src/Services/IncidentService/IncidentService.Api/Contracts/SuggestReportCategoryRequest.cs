using System.ComponentModel.DataAnnotations;
using IncidentService.Application.Reports;

namespace IncidentService.Api.Contracts;

/// <summary>Запрос подсказки категории по описанию обращения.</summary>
public sealed class SuggestReportCategoryRequest
{
    /// <summary>Описание проблемы.</summary>
    [Required(ErrorMessage = "Описание обязательно.")]
    [MinLength(
        ReportCategorySuggestionRules.MinDescriptionLength,
        ErrorMessage = "Описание слишком короткое.")]
    [MaxLength(
        ReportCategorySuggestionRules.MaxDescriptionLength,
        ErrorMessage = "Описание длиннее 4000 символов.")]
    public string Description { get; init; } = string.Empty;

    /// <summary>Вид объекта из справочника NSI. Необязателен.</summary>
    [MaxLength(
        ReportCategorySuggestionRules.MaxAssetKindCodeLength,
        ErrorMessage = "Код вида объекта длиннее 64 символов.")]
    public string? AssetKindCode { get; init; }
}
