using IncidentService.Domain.Incidents;

namespace IncidentService.Api.Contracts;

/// <summary>Query-параметры списка инцидентов.</summary>
public sealed class IncidentListRequest
{
    /// <summary>Фильтр по статусу инцидента.</summary>
    public IncidentStatus? Status { get; init; }

    /// <summary>Фильтр по состоянию последнего окна подтверждения.</summary>
    public ComplaintWindowStatus? WindowStatus { get; init; }

    /// <summary>Фильтр по коду категории.</summary>
    public string? CategoryCode { get; init; }

    /// <summary>Фильтр по жителю; используется только CityAdmin.</summary>
    public Guid? ResidentId { get; init; }

    /// <summary>Номер страницы, начиная с 1.</summary>
    public int? Page { get; init; }

    /// <summary>Размер страницы, от 1 до 100.</summary>
    public int? PageSize { get; init; }
}
