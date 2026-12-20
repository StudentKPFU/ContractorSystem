namespace DispatchService.Application.Assignments;

/// <summary>
/// Читает доступных исполнителей и бригады из локальных проекций NSI.
/// </summary>
/// <remarks>
/// Порт находится в Application, реализация — в Infrastructure поверх <c>DispatchDbContext</c>.
/// Он не заменяет проверку принадлежности наряда организации: её выполняют обработчики команд.
/// </remarks>
public interface IAssigneeRosterQuery
{
    /// <summary>Находит сотрудника в указанной организации.</summary>
    /// <param name="workerId">Идентификатор сотрудника.</param>
    /// <param name="organizationId">Ожидаемая организация.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Сотрудник или <c>null</c>, если проекция не найдена.</returns>
    Task<AssigneeWorker?> FindWorkerAsync(
        Guid workerId,
        Guid organizationId,
        CancellationToken cancellationToken);

    /// <summary>Находит бригаду в указанной организации вместе с составом.</summary>
    /// <param name="teamId">Идентификатор бригады.</param>
    /// <param name="organizationId">Ожидаемая организация.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Бригада или <c>null</c>, если проекция не найдена.</returns>
    Task<AssigneeTeam?> FindTeamAsync(
        Guid teamId,
        Guid organizationId,
        CancellationToken cancellationToken);

    /// <summary>Возвращает варианты назначения организации для интерфейса диспетчера.</summary>
    /// <param name="organizationId">Организация сотрудника.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Активные допустимые исполнители и бригады организации.</returns>
    Task<AssignmentOptions> GetAssignmentOptionsAsync(
        Guid organizationId,
        CancellationToken cancellationToken);
}
