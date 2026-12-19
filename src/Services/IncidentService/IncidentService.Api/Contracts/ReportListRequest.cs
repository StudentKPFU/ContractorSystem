using IncidentService.Domain.Incidents;

namespace IncidentService.Api.Contracts;

/// <summary>Query-параметры списка обращений жителя.</summary>
public sealed class ReportListRequest
{
    /// <summary>Фильтр по статусу связанного инцидента.</summary>
    public IncidentStatus? IncidentStatus { get; init; }

    /// <summary>Номер страницы, начиная с 1.</summary>
    public int? Page { get; init; }

    /// <summary>Размер страницы, от 1 до 100.</summary>
    public int? PageSize { get; init; }
}
