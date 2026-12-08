namespace NSIService.Domain.Organizations;

/// <summary>
/// Состояние организации-подрядчика.
/// </summary>
public enum OrganizationStatus
{
    /// <summary>Работает, может получать наряды.</summary>
    Active,

    /// <summary>Приостановлена: наряды не назначаются, действующие остаются.</summary>
    Suspended,

    /// <summary>Договор прекращён.</summary>
    Terminated,
}
