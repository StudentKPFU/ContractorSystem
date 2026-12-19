namespace IncidentService.Domain.Incidents;

/// <summary>Состояние окна подтверждения жителем.</summary>
public enum ComplaintWindowStatus
{
    /// <summary>Окно открыто, решение жителя ещё не принято.</summary>
    Open,

    /// <summary>Житель подтвердил устранение.</summary>
    Confirmed,

    /// <summary>Житель заявил претензию.</summary>
    Rejected,

    /// <summary>Окно истекло без решения жителя.</summary>
    Expired,
}
