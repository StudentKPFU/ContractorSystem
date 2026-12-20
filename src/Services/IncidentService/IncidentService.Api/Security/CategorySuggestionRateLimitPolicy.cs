namespace IncidentService.Api.Security;

/// <summary>Имена политик ограничения частоты запросов Incident API.</summary>
internal static class CategorySuggestionRateLimitPolicy
{
    /// <summary>Политика endpoint подсказки категории обращения.</summary>
    public const string Name = "category-suggestions";
}
