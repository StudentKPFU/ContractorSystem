namespace NSIService.Domain.Employees;

/// <summary>
/// Участие сотрудника в бригаде.
/// </summary>
/// <remarks>
/// Ключ составной: «бригада + сотрудник». Запись закрывается датой выхода, а не удаляется,
/// чтобы сохранить историю назначений на наряды.
/// </remarks>
public sealed class TeamMember
{
    private TeamMember()
    {
    }

    private TeamMember(Guid teamId, Guid employeeId, TeamMemberRole roleInTeam, DateTimeOffset joinedAt)
    {
        TeamId = teamId;
        EmployeeId = employeeId;
        RoleInTeam = roleInTeam;
        JoinedAt = joinedAt;
        IsActive = true;
    }

    /// <summary>Бригада.</summary>
    public Guid TeamId { get; private set; }

    /// <summary>Сотрудник.</summary>
    public Guid EmployeeId { get; private set; }

    /// <summary>Роль в бригаде.</summary>
    public TeamMemberRole RoleInTeam { get; private set; }

    /// <summary>Признак участия в бригаде.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Момент вступления в бригаду.</summary>
    public DateTimeOffset JoinedAt { get; private set; }

    /// <summary>Момент выхода из бригады.</summary>
    public DateTimeOffset? LeftAt { get; private set; }

    /// <summary>Добавляет сотрудника в бригаду.</summary>
    /// <param name="teamId">Бригада.</param>
    /// <param name="employeeId">Сотрудник.</param>
    /// <param name="roleInTeam">Роль в бригаде.</param>
    /// <param name="joinedAt">Момент вступления.</param>
    /// <returns>Новая запись состава.</returns>
    public static TeamMember Create(Guid teamId, Guid employeeId, TeamMemberRole roleInTeam, DateTimeOffset joinedAt)
        => new(
            Guard.NotEmpty(teamId, nameof(teamId)),
            Guard.NotEmpty(employeeId, nameof(employeeId)),
            roleInTeam,
            joinedAt);

    /// <summary>Выводит сотрудника из бригады.</summary>
    /// <param name="at">Момент выхода.</param>
    public void Leave(DateTimeOffset at)
    {
        if (LeftAt is not null)
        {
            throw new InvalidOperationException("Сотрудник уже вышел из бригады.");
        }

        if (at < JoinedAt)
        {
            throw new ArgumentOutOfRangeException(nameof(at), at, "Выход не может быть раньше вступления.");
        }

        IsActive = false;
        LeftAt = at;
    }
}
