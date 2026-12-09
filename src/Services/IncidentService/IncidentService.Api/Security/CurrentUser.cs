using System.Security.Claims;
using IncidentService.Application.Abstractions;

namespace IncidentService.Api.Security;

/// <summary>
/// Текущий пользователь из токена Keycloak.
/// </summary>
/// <remarks>
/// Шлюз проверяет сессию и передаёт сервису токен в заголовке <c>Authorization</c>; сервис
/// проверяет подпись сам (JwtBearer) и читает идентификаторы из claim'ов. Житель
/// идентифицируется <c>sub</c> — это учётная запись Keycloak; сотрудник — <c>employeeId</c>
/// (entryUUID из LDAP, ADR-016). <c>organizationId</c> заполнен только у сотрудников.
/// </remarks>
public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    /// <inheritdoc />
    public Guid? UserId => ReadClaim("employeeId") ?? ReadClaim("sub");

    /// <inheritdoc />
    public Guid? OrganizationId => ReadClaim("organizationId");

    /// <inheritdoc />
    public IReadOnlyCollection<string> Roles =>
        accessor.HttpContext?.User.FindAll("roles").Select(claim => claim.Value).ToArray() ?? [];

    private Guid? ReadClaim(string claimType)
    {
        var value = accessor.HttpContext?.User.FindFirstValue(claimType);

        return Guid.TryParse(value, out var parsed) ? parsed : null;
    }
}
