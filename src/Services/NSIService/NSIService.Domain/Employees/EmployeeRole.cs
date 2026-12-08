namespace NSIService.Domain.Employees;

/// <summary>
/// Роль сотрудника организации.
/// </summary>
public enum EmployeeRole
{
    /// <summary>Диспетчер: принимает наряды и распределяет их по бригадам.</summary>
    Dispatcher,

    /// <summary>Исполнитель: работает на месте.</summary>
    Worker,

    /// <summary>Штатный бригадир.</summary>
    Foreman,

    /// <summary>Прочая роль, не участвующая в нарядах.</summary>
    Other,
}
