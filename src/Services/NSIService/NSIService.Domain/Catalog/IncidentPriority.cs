namespace NSIService.Domain.Catalog;

/// <summary>
/// Приоритет инцидента: влияет на выбор норматива SLA и порядок разбора.
/// </summary>
public enum IncidentPriority
{
    /// <summary>Критичный: угроза жизни, тепла или воды для многих жителей.</summary>
    Critical,

    /// <summary>Обычный приоритет.</summary>
    Normal,

    /// <summary>Низкий приоритет.</summary>
    Low,
}
