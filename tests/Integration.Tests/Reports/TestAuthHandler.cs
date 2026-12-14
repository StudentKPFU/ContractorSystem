using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Integration.Tests.Reports;

/// <summary>
/// Подменяет проверку токена в интеграционных тестах Incident API.
/// </summary>
/// <remarks>
/// Настоящий JwtBearer требует доступного Keycloak с реалмом, которого в тестах нет.
/// Обработчик собирает того же пользователя, что пришёл бы из токена: идентификатор
/// передаётся заголовком <c>X-Test-UserId</c> и попадает в claim <c>sub</c>.
/// По умолчанию пользователь получает роль <c>Resident</c>; заголовок <c>X-Test-Roles</c>
/// позволяет явно задать роли (например, сотрудника для проверки прав File Storage).
/// Проверка подписи токена покрывается отдельно, ручным сценарием на живом стенде.
/// </remarks>
internal sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    /// <summary>Имя схемы тестовой аутентификации.</summary>
    public const string SchemeName = "Test";

    /// <summary>Заголовок с идентификатором пользователя (sub) для тестов.</summary>
    public const string UserHeader = "X-Test-UserId";

    /// <summary>Заголовок с employeeId сотрудника для тестов.</summary>
    public const string EmployeeIdHeader = "X-Test-EmployeeId";

    /// <summary>Заголовок с organizationId сотрудника для тестов.</summary>
    public const string OrganizationIdHeader = "X-Test-OrganizationId";

    /// <summary>Заголовок с ролями через запятую для тестов.</summary>
    public const string RolesHeader = "X-Test-Roles";

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var value = Request.Headers[UserHeader].ToString();
        var employeeValue = Request.Headers[EmployeeIdHeader].ToString();
        var organizationValue = Request.Headers[OrganizationIdHeader].ToString();

        var hasUser = Guid.TryParse(value, out var userId);
        var hasEmployee = Guid.TryParse(employeeValue, out var employeeId);

        if (!hasUser && !hasEmployee)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = new List<Claim>();

        if (hasUser)
        {
            claims.Add(new Claim("sub", userId.ToString()));
            claims.Add(new Claim("preferred_username", value));
        }

        if (hasEmployee)
        {
            claims.Add(new Claim("employeeId", employeeId.ToString()));
        }

        if (Guid.TryParse(organizationValue, out var organizationId))
        {
            claims.Add(new Claim("organizationId", organizationId.ToString()));
        }

        var roles = Request.Headers[RolesHeader].ToString();

        if (string.IsNullOrWhiteSpace(roles))
        {
            claims.Add(new Claim("roles", "Resident"));
        }
        else
        {
            claims.AddRange(
                roles.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(role => new Claim("roles", role)));
        }

        var identity = new ClaimsIdentity(claims, SchemeName, "preferred_username", "roles");

        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
