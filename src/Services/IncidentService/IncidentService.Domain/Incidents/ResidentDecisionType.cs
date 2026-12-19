namespace IncidentService.Domain.Incidents;

/// <summary>Решение жителя по результату работ.</summary>
public enum ResidentDecisionType
{
    /// <summary>Устранение подтверждено.</summary>
    Confirmed,

    /// <summary>Заявлена претензия к результату работ.</summary>
    Rejected,
}
