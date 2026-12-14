using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;

namespace ApiGateway.Infrastructure;

/// <summary>
/// Выдаёт действующий access token для исходящего запроса и обновляет его при истечении.
/// </summary>
/// <remarks>
/// Токены хранятся в тикете аутентификации, а не в cookie и не на клиенте. Шлюз подставляет
/// <c>Authorization: Bearer</c> в проксируемый запрос: сервисы получают токен, браузер — нет.
/// Обновление выполняется по <c>refresh_token</c>, чтобы пользователь не перелогинивался
/// каждые 15 минут. Если обновить не удалось (refresh истёк или отозван), тикет удаляется —
/// следующий запрос уйдёт на повторный вход.
/// </remarks>
/// <param name="httpClientFactory">Фабрика исходящих клиентов.</param>
/// <param name="keycloakOptions">Адрес и учётные данные клиента Keycloak.</param>
/// <param name="logger">Логгер.</param>
public sealed class TokenRefreshService(
    IHttpClientFactory httpClientFactory,
    IOptions<KeycloakOptions> keycloakOptions,
    ILogger<TokenRefreshService> logger)
{
    private static readonly TimeSpan RefreshThreshold = TimeSpan.FromSeconds(30);

    private readonly KeycloakOptions _keycloak = keycloakOptions.Value;

    /// <summary>
    /// Возвращает действующий access token или <c>null</c>, если пользователь не аутентифицирован.
    /// </summary>
    /// <param name="context">Текущий HTTP-контекст: из него читается cookie-тикет.</param>
    /// <returns>Access token либо <c>null</c>.</returns>
    public async Task<string?> GetOrRefreshAccessTokenAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var result = await context.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        if (!result.Succeeded || result.Properties is null)
        {
            return null;
        }

        var properties = result.Properties;
        var accessToken = properties.GetTokenValue("access_token");
        var refreshToken = properties.GetTokenValue("refresh_token");

        if (string.IsNullOrEmpty(accessToken))
        {
            return null;
        }

        var expiresAtValue = properties.GetTokenValue("expires_at");
        if (DateTimeOffset.TryParse(expiresAtValue, CultureInfo.InvariantCulture, out var expiresAt)
            && expiresAt - RefreshThreshold > DateTimeOffset.UtcNow)
        {
            return accessToken;
        }

        if (string.IsNullOrEmpty(refreshToken))
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return null;
        }

        return await RefreshAsync(context, result, refreshToken);
    }

    private async Task<string?> RefreshAsync(
        HttpContext context,
        AuthenticateResult result,
        string refreshToken)
    {
        try
        {
            var client = httpClientFactory.CreateClient(nameof(TokenRefreshService));
            var tokenEndpoint = $"{_keycloak.Authority.TrimEnd('/')}/protocol/openid-connect/token";

            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = refreshToken,
                ["client_id"] = _keycloak.ClientId,
                ["client_secret"] = _keycloak.ClientSecret,
            });

            var response = await client.PostAsync(tokenEndpoint, content, context.RequestAborted);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Keycloak отклонил обновление токена: {StatusCode}. Пользователь выходит из системы.",
                    (int)response.StatusCode);

                await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return null;
            }

            var token = await response.Content.ReadFromJsonAsync<KeycloakTokenResponse>(
                KeycloakTokenJsonContext.Default.KeycloakTokenResponse,
                context.RequestAborted);

            if (token is null || string.IsNullOrEmpty(token.AccessToken))
            {
                await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return null;
            }

            var properties = result.Properties!;
            properties.UpdateTokenValue("access_token", token.AccessToken);

            if (!string.IsNullOrEmpty(token.RefreshToken))
            {
                properties.UpdateTokenValue("refresh_token", token.RefreshToken);
            }

            var newExpiresAt = DateTimeOffset.UtcNow.AddSeconds(token.ExpiresIn);
            properties.UpdateTokenValue("expires_at", newExpiresAt.ToString("o", CultureInfo.InvariantCulture));

            // Тикет записывается в Redis по тому же ключу: cookie в браузере не меняется.
            await context.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                result.Principal!,
                properties);

            return token.AccessToken;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Не удалось обновить токен в Keycloak.");
            return null;
        }
    }
}

/// <summary>
/// Ответ токен-эндпоинта Keycloak.
/// </summary>
public sealed class KeycloakTokenResponse
{
    /// <summary>Токен доступа.</summary>
    [JsonPropertyName("access_token")]
    public string? AccessToken { get; set; }

    /// <summary>Токен обновления.</summary>
    [JsonPropertyName("refresh_token")]
    public string? RefreshToken { get; set; }

    /// <summary>Время жизни access token в секундах.</summary>
    [JsonPropertyName("expires_in")]
    public int ExpiresIn { get; set; }
}

/// <summary>
/// Источник генерации JSON для <see cref="KeycloakTokenResponse"/>.
/// </summary>
[JsonSerializable(typeof(KeycloakTokenResponse))]
internal sealed partial class KeycloakTokenJsonContext : JsonSerializerContext
{
}
