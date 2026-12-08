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
/// Проверка подписи токена покрывается отдельно, ручным сценарием на живом стенде.
/// </remarks>
internal sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    /// <summary>Имя схемы тестовой аутентификации.</summary>
    public const string SchemeName = "Test";

    /// <summary>Заголовок с идентификатором жителя для тестов.</summary>
    public const string UserHeader = "X-Test-UserId";

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var value = Request.Headers[UserHeader].ToString();

        if (!Guid.TryParse(value, out var userId))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var identity = new ClaimsIdentity(
            [
                new Claim("sub", userId.ToString()),
                new Claim("preferred_username", value),
                new Claim("roles", "Resident"),
            ],
            SchemeName);

        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
