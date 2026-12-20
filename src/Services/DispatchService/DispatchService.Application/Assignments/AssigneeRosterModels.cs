namespace DispatchService.Application.Assignments;

/// <summary>Сотрудник, доступный для назначения, из локальной проекции NSI.</summary>
/// <param name="Id">Идентификатор сотрудника.</param>
/// <param name="OrganizationId">Организация сотрудника.</param>
/// <param name="DisplayName">Отображаемое имя.</param>
/// <param name="Role">Роль сотрудника в NSI.</param>
/// <param name="CanBeLead">Может ли быть главным в назначенной группе.</param>
/// <param name="IsActive">Признак активного сотрудника.</param>
public sealed record AssigneeWorker(
    Guid Id,
    Guid OrganizationId,
    string DisplayName,
    string Role,
    bool CanBeLead,
    bool IsActive);

/// <summary>Бригада и её состав из локальных проекций NSI.</summary>
/// <param name="Id">Идентификатор бригады.</param>
/// <param name="OrganizationId">Организация бригады.</param>
/// <param name="Name">Наименование бригады.</param>
/// <param name="IsActive">Признак активной бригады.</param>
/// <param name="ForemanWorkerId">Штатный бригадир.</param>
/// <param name="Members">Все участники бригады, включая неактивных.</param>
public sealed record AssigneeTeam(
    Guid Id,
    Guid OrganizationId,
    string Name,
    bool IsActive,
    Guid? ForemanWorkerId,
    IReadOnlyList<AssigneeTeamMember> Members);

/// <summary>Участник бригады.</summary>
/// <param name="WorkerId">Идентификатор сотрудника.</param>
/// <param name="RoleInTeam">Роль в бригаде.</param>
/// <param name="IsActive">Признак активного участия.</param>
/// <param name="LeftAt">Момент выхода из бригады.</param>
/// <param name="Worker">Данные сотрудника, если его проекция найдена в той же организации.</param>
public sealed record AssigneeTeamMember(
    Guid WorkerId,
    string RoleInTeam,
    bool IsActive,
    DateTimeOffset? LeftAt,
    AssigneeWorker? Worker);

/// <summary>Варианты назначения для диспетчера: доступные исполнители и бригады организации.</summary>
/// <param name="Workers">Активные сотрудники с допустимой ролью, которых можно назначить.</param>
/// <param name="Teams">Активные бригады с активным допустимым составом.</param>
public sealed record AssignmentOptions(
    IReadOnlyList<AssignmentWorkerOption> Workers,
    IReadOnlyList<AssignmentTeamOption> Teams);

/// <summary>Исполнитель, доступный для назначения в интерфейсе диспетчера.</summary>
/// <param name="Id">Идентификатор сотрудника.</param>
/// <param name="DisplayName">Отображаемое имя.</param>
/// <param name="Role">Роль сотрудника в NSI.</param>
/// <param name="CanBeLead">Может ли быть главным в назначенной группе.</param>
public sealed record AssignmentWorkerOption(
    Guid Id,
    string DisplayName,
    string Role,
    bool CanBeLead);

/// <summary>Бригада, доступная для назначения в интерфейсе диспетчера.</summary>
/// <param name="Id">Идентификатор бригады.</param>
/// <param name="Name">Наименование бригады.</param>
/// <param name="ForemanWorkerId">Штатный бригадир из проекции бригады.</param>
/// <param name="ForemanDisplayName">Имя штатного бригадира, если проекция сотрудника найдена.</param>
/// <param name="Members">Активные участники бригады, которых можно назначить.</param>
public sealed record AssignmentTeamOption(
    Guid Id,
    string Name,
    Guid? ForemanWorkerId,
    string? ForemanDisplayName,
    IReadOnlyList<AssignmentTeamMemberOption> Members);

/// <summary>Участник бригады, доступный для назначения.</summary>
/// <param name="WorkerId">Идентификатор сотрудника.</param>
/// <param name="DisplayName">Отображаемое имя.</param>
/// <param name="Role">Роль сотрудника в NSI.</param>
/// <param name="CanBeLead">Может ли быть главным в назначенной группе.</param>
public sealed record AssignmentTeamMemberOption(
    Guid WorkerId,
    string DisplayName,
    string Role,
    bool CanBeLead);
