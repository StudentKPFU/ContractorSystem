using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DispatchService.Infrastructure.Catalog;

/// <summary>
/// Получает сервисный токен Keycloak по client credentials и кеширует его до истечения.
/// </summary>
/// <remarks>
/// Токен нужен для вызовов NSI: сервис проверяет подпись и audience, поэтому анонимный вызов
/// получит <c>401</c>. Токен обновляется за 30 секунд до истечения.
/// </remarks>
/// <param name="httpClient">HTTP-клиент для запросов к Keycloak.</param>
/// <param name="options">Параметры клиента.</param>
/// <param name="logger">Журнал.</param>
public sealed class ClientCredentialsTokenProvider(
    HttpClient httpClient,
    IOptions<ServiceTokenOptions> options,
    ILogger<ClientCredentialsTokenProvider> logger) : IClientCredentialsTokenProvider
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private string? _token;
    private DateTimeOffset _expiresAt = DateTimeOffset.MinValue;

    /// <inheritdoc />
    public async Task<string> GetAuthorizationHeaderAsync(CancellationToken cancellationToken)
    {
        if (_token is { } cached && DateTimeOffset.UtcNow < _expiresAt)
        {
            return $"Bearer {cached}";
        }

        await _lock.WaitAsync(cancellationToken);

        try
        {
            if (_token is { } current && DateTimeOffset.UtcNow < _expiresAt)
            {
                return $"Bearer {current}";
            }

            var settings = options.Value;

            using var request = new HttpRequestMessage(HttpMethod.Post, settings.TokenEndpoint)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = settings.ClientId,
                    ["client_secret"] = settings.ClientSecret,
                }),
            };

            using var response = await httpClient.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new InvalidOperationException(
                    $"Keycloak не выдал сервисный токен: {(int)response.StatusCode} {body}");
            }

            var payload = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken)
                ?? throw new InvalidOperationException("Пустой ответ token endpoint.");

            _token = payload.AccessToken;
            _expiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(1, payload.ExpiresIn - 30));

            logger.LogDebug("Сервисный токен получен, действует до {ExpiresAt}.", _expiresAt);

            return $"Bearer {_token}";
        }
        finally
        {
            _lock.Release();
        }
    }

    private sealed record TokenResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; init; } = string.Empty;

        [JsonPropertyName("expires_in")]
        public int ExpiresIn { get; init; }
    }
}
