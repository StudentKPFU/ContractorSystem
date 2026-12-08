namespace NSIService.Domain.Employees;

/// <summary>
/// Вид бригады.
/// </summary>
public enum TeamKind
{
    /// <summary>Бригада с закреплённым составом.</summary>
    Crew,

    /// <summary>Отдельная рабочая группа под конкретный наряд.</summary>
    Brigade,
}
