using System.Security.Claims;
using FileStorageService.Application.Abstractions;
using Microsoft.AspNetCore.Http;

namespace FileStorageService.Api.Security;

/// <summary>
/// Текущий пользователь из проверенного JWT.
/// </summary>
/// <remarks>
/// Клеймы Keycloak: <c>employeeId</c> у сотрудника, <c>sub</c> у жителя, <c>organizationId</c> —
/// организация сотрудника (entryUUID из LDAP), <c>roles</c> — роли. Сервис не доверяет заголовкам.
/// </remarks>
/// <param name="httpContextAccessor">Доступ к текущему HTTP-контексту.</param>
public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    /// <inheritdoc />
    public Guid UserId
        => ParseGuid(Principal.FindFirst("employeeId")?.Value ?? Principal.FindFirst("sub")?.Value);

    /// <inheritdoc />
    public Guid? OrganizationId
        => ParseOptionalGuid(Principal.FindFirst("organizationId")?.Value);

    /// <inheritdoc />
    public IReadOnlyCollection<string> Roles
        => [.. Principal.FindAll("roles").Select(claim => claim.Value)];

    private ClaimsPrincipal Principal
        => httpContextAccessor.HttpContext?.User
           ?? throw new InvalidOperationException("Текущий пользователь доступен только в рамках HTTP-запроса.");

    private static Guid ParseGuid(string? value)
        => Guid.TryParse(value, out var id) ? id : Guid.Empty;

    private static Guid? ParseOptionalGuid(string? value)
        => Guid.TryParse(value, out var id) ? id : null;
}
