using System.Security.Claims;
using ApiGateway.Configuration;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApiGateway.Controllers;

/// <summary>
/// Вход, выход и сведения о текущем пользователе для клиентского приложения.
/// </summary>
[ApiController]
public sealed class AuthController : ControllerBase
{
    /// <summary>
    /// Начинает вход в Keycloak с возвратом на указанный локальный путь.
    /// </summary>
    /// <param name="returnUrl">Локальный путь клиента для возврата после входа.</param>
    [HttpGet("/login")]
    [AllowAnonymous]
    public IActionResult Login([FromQuery] string? returnUrl)
    {
        // Возврат только на локальный путь: внешний адрес в returnUrl — открытый редирект.
        var target = IsLocalUrl(returnUrl) ? returnUrl! : "/";

        if (User.Identity?.IsAuthenticated == true)
        {
            return Redirect(target);
        }

        return Challenge(
            new AuthenticationProperties { RedirectUri = target },
            OpenIdConnectDefaults.AuthenticationScheme);
    }

    /// <summary>
    /// Завершает сессию шлюза и сессию в Keycloak.
    /// </summary>
    [HttpGet("/logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignOutAsync(OpenIdConnectDefaults.AuthenticationScheme);

        return new EmptyResult();
    }

    /// <summary>
    /// Возвращает сведения о текущем пользователе; анонимному отвечает 401 <c>problem+json</c>.
    /// </summary>
    [HttpGet("/api/auth/me")]
    [AllowAnonymous]
    public IActionResult Me()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Problem(
                title: "Требуется вход",
                detail: "Пользователь не аутентифицирован.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var roles = User.FindAll(Roles.ClaimType).Select(claim => claim.Value).ToArray();

        // Отдельного claim residentId в токене пока нет (STUB-34): житель идентифицируется sub.
        var residentId = ReadGuid(User, "residentId");
        if (residentId is null && roles.Contains(Roles.Resident))
        {
            residentId = ReadGuid(User, "sub");
        }

        return Ok(new
        {
            username = User.Identity.Name,
            roles,
            employeeId = ReadGuid(User, "employeeId"),
            organizationId = ReadGuid(User, "organizationId"),
            residentId,
        });
    }

    private static Guid? ReadGuid(ClaimsPrincipal user, string claimType)
    {
        var value = user.FindFirstValue(claimType);

        return Guid.TryParse(value, out var parsed) ? parsed : null;
    }

    private static bool IsLocalUrl(string? url)
        => !string.IsNullOrEmpty(url)
            && url.StartsWith('/')
            && !url.StartsWith("//", StringComparison.Ordinal)
            && !url.StartsWith("/\\", StringComparison.Ordinal);
}
