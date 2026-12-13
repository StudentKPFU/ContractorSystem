namespace FileStorageService.Application.Abstractions;

/// <summary>
/// Текущий пользователь запроса, взятый из проверенного JWT.
/// </summary>
/// <remarks>
/// Идентификаторы приходят из клеймов Keycloak: <c>employeeId</c> (сотрудник) или <c>sub</c> (житель),
/// организация — из <c>organizationId</c>. Сервис не доверяет заголовкам и не ходит в LDAP.
/// </remarks>
public interface ICurrentUser
{
    /// <summary>Идентификатор пользователя; <see cref="Guid.Empty"/>, если в токене его нет.</summary>
    Guid UserId { get; }

    /// <summary>Организация сотрудника; <c>null</c> у жителя или при отсутствии клейма.</summary>
    Guid? OrganizationId { get; }

    /// <summary>Роли пользователя из токена.</summary>
    IReadOnlyCollection<string> Roles { get; }
}
