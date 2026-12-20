namespace IncidentService.Application.Reports;

/// <summary>Ограничения входных данных и ответа подсказки категории обращения.</summary>
public static class ReportCategorySuggestionRules
{
    /// <summary>Минимальная длина описания после удаления пробелов по краям.</summary>
    public const int MinDescriptionLength = 10;

    /// <summary>Максимальная длина описания после удаления пробелов по краям.</summary>
    public const int MaxDescriptionLength = 4000;

    /// <summary>Максимальная длина кода вида объекта.</summary>
    public const int MaxAssetKindCodeLength = 64;

    /// <summary>Максимальная длина пояснения к подсказке.</summary>
    public const int MaxReasonLength = 150;
}
