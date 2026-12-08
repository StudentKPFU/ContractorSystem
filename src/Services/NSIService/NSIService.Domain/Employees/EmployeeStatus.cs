namespace NSIService.Domain.Employees;

/// <summary>
/// Состояние сотрудника.
/// </summary>
public enum EmployeeStatus
{
    /// <summary>Работает.</summary>
    Active,

    /// <summary>Временно отстранён: наряды не назначаются.</summary>
    Suspended,

    /// <summary>Уволен.</summary>
    Dismissed,
}
