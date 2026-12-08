namespace IncidentService.Application.Abstractions;

/// <summary>
/// Текущий пользователь запроса.
/// </summary>
/// <remarks>
/// Сейчас реализация читает заглушку из заголовков (только Development). Когда появится
/// аутентификация Keycloak (S-01/S-02), меняется только реализация: контроллеры и обработчики
/// продолжают работать с этим интерфейсом.
/// </remarks>
public interface ICurrentUser
{
    /// <summary>Идентификатор пользователя. Для жителя — <c>residentId</c>.</summary>
    Guid? UserId { get; }

    /// <summary>Организация сотрудника. Для жителя не заполняется.</summary>
    Guid? OrganizationId { get; }

    /// <summary>Роли пользователя из claim <c>roles</c> (realm-роли Keycloak).</summary>
    IReadOnlyCollection<string> Roles { get; }
}
