using System.Globalization;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using ApiGateway.Configuration;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;

namespace ApiGateway.Infrastructure;

/// <summary>
/// Локальный вход и выход для консоли ручного теста.
/// </summary>
/// <remarks>
/// Получает токены через direct grant локального клиента Keycloak и создаёт обычный
/// cookie-тикет Gateway. Поэтому дальше браузер работает через Gateway и его YARP-маршруты.
/// Это Development-only инструмент, не production-аутентификация.
/// </remarks>
public static class ManualAuthEndpoints
{
    /// <summary>Регистрирует endpoint'ы ручного входа.</summary>
    /// <param name="endpoints">Endpoint'ы приложения.</param>
    /// <returns>Тот же builder.</returns>
    public static IEndpointRouteBuilder MapManualAuth(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapPost("/manual-auth/login", (Delegate)LoginAsync).AllowAnonymous();
        endpoints.MapPost("/manual-auth/logout", (Delegate)LogoutAsync).AllowAnonymous();
        endpoints.MapGet("/manual-auth/me", (Delegate)CurrentUser).AllowAnonymous();

        return endpoints;
    }

    private static async Task<IResult> LoginAsync(
        HttpContext context,
        ManualLoginRequest request,
        IHttpClientFactory httpClientFactory,
        IOptions<KeycloakOptions> keycloakOptions,
        IOptions<ManualTestOptions> manualTestOptions,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            return Results.BadRequest(new { error = "Логин и пароль обязательны." });
        }

        var keycloak = keycloakOptions.Value;
        var manual = manualTestOptions.Value;
        var tokenEndpoint = $"{keycloak.Authority.TrimEnd('/')}/protocol/openid-connect/token";

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = manual.ClientId,
            ["client_secret"] = manual.ClientSecret,
            ["username"] = request.Username,
            ["password"] = request.Password,
            ["scope"] = "openid",
        });

        var client = httpClientFactory.CreateClient(nameof(ManualAuthEndpoints));
        using var response = await client.PostAsync(tokenEndpoint, content, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return Results.Problem(
                title: "Не удалось войти",
                detail: "Keycloak отклонил логин или пароль тестового аккаунта.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var token = await response.Content.ReadFromJsonAsync<KeycloakTokenResponse>(
            cancellationToken);

        if (token is null || string.IsNullOrWhiteSpace(token.AccessToken))
        {
            return Results.Problem(
                title: "Не удалось войти",
                detail: "Keycloak не вернул access token.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var claims = ReadClaims(token.AccessToken);
        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme,
            "preferred_username",
            Roles.ClaimType);
        var principal = new ClaimsPrincipal(identity);

        var properties = new AuthenticationProperties();
        properties.StoreTokens(
        [
            new AuthenticationToken { Name = "access_token", Value = token.AccessToken },
            new AuthenticationToken { Name = "refresh_token", Value = token.RefreshToken ?? string.Empty },
            new AuthenticationToken
            {
                Name = "expires_at",
                Value = DateTimeOffset.UtcNow
                    .AddSeconds(token.ExpiresIn)
                    .ToString("o", CultureInfo.InvariantCulture),
            },
        ]);

        await context.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            properties);

        return Results.Ok(CreateUser(principal));
    }

    private static async Task<IResult> LogoutAsync(HttpContext context)
    {
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        return Results.NoContent();
    }

    private static IResult CurrentUser(HttpContext context)
        => context.User.Identity?.IsAuthenticated == true
            ? Results.Ok(CreateUser(context.User))
            : Results.Unauthorized();

    private static object CreateUser(ClaimsPrincipal principal)
        => new
        {
            user = principal.Identity?.Name,
            roles = principal.FindAll(Roles.ClaimType).Select(claim => claim.Value).ToArray(),
            employeeId = principal.FindFirst("employeeId")?.Value,
            organizationId = principal.FindFirst("organizationId")?.Value,
            sub = principal.FindFirst("sub")?.Value,
        };

    private static List<Claim> ReadClaims(string accessToken)
    {
        var parts = accessToken.Split('.');
        if (parts.Length < 2)
        {
            throw new InvalidOperationException("Keycloak вернул некорректный access token.");
        }

        var payload = parts[1].Replace('-', '+').Replace('_', '/');
        payload = (payload.Length % 4) switch
        {
            2 => payload + "==",
            3 => payload + "=",
            _ => payload,
        };

        using var document = JsonDocument.Parse(
            Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
        var claims = new List<Claim>();

        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in property.Value.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        claims.Add(new Claim(property.Name, item.GetString()!));
                    }
                }
            }
            else if (property.Value.ValueKind == JsonValueKind.String)
            {
                claims.Add(new Claim(property.Name, property.Value.GetString()!));
            }
        }

        return claims;
    }
}

/// <summary>Тело запроса ручного входа.</summary>
/// <param name="Username">Логин тестового аккаунта.</param>
/// <param name="Password">Пароль тестового аккаунта.</param>
public sealed record ManualLoginRequest(string Username, string Password);
