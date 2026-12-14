namespace DispatchService.Application.Abstractions;

/// <summary>
/// Текущий пользователь запроса.
/// </summary>
/// <remarks>
/// Реализация читает проверенный JWT Keycloak. Для сотрудника идентификатор берётся из
/// <c>employeeId</c>, для жителя — из <c>sub</c>; <c>organizationId</c> заполнен только
/// у сотрудника.
/// </remarks>
public interface ICurrentUser
{
    /// <summary>Идентификатор пользователя.</summary>
    Guid? UserId { get; }

    /// <summary>Организация сотрудника.</summary>
    Guid? OrganizationId { get; }

    /// <summary>Роли пользователя из claim <c>roles</c>.</summary>
    IReadOnlyCollection<string> Roles { get; }
}
