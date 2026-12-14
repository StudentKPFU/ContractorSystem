using System.Security.Claims;
using DispatchService.Application.Abstractions;
using Microsoft.AspNetCore.Http;

namespace DispatchService.Api.Security;

/// <summary>
/// Текущий пользователь из проверенного JWT Keycloak.
/// </summary>
/// <param name="httpContextAccessor">Доступ к текущему HTTP-контексту.</param>
public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    /// <inheritdoc />
    public Guid? UserId
        => ParseOptionalGuid(
            Principal.FindFirst("employeeId")?.Value ?? Principal.FindFirst("sub")?.Value);

    /// <inheritdoc />
    public Guid? OrganizationId
        => ParseOptionalGuid(Principal.FindFirst("organizationId")?.Value);

    /// <inheritdoc />
    public IReadOnlyCollection<string> Roles
        => [.. Principal.FindAll("roles").Select(claim => claim.Value)];

    private ClaimsPrincipal Principal
        => httpContextAccessor.HttpContext?.User
           ?? throw new InvalidOperationException("Текущий пользователь доступен только в рамках HTTP-запроса.");

    private static Guid? ParseOptionalGuid(string? value)
        => Guid.TryParse(value, out var id) ? id : null;
}
