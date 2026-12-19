using System.Net.Http.Json;
using System.Text.Json;

namespace ContractorSystem.Web.Services;

/// <summary>
/// HTTP-клиент к API шлюза: разбирает <c>problem+json</c> и приводит ошибки к <see cref="ApiException"/>.
/// </summary>
public sealed class ApiClient(HttpClient http)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Выполняет GET-запрос.
    /// </summary>
    /// <typeparam name="T">Тип ожидаемого ответа.</typeparam>
    /// <param name="url">Относительный адрес API.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Разобранный ответ.</returns>
    /// <exception cref="ApiException">Сервис вернул ошибку.</exception>
    public async Task<T> GetAsync<T>(string url, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);

        return await SendAsync<T>(request, cancellationToken);
    }

    /// <summary>
    /// Выполняет POST-запрос без тела.
    /// </summary>
    /// <typeparam name="TResponse">Тип ожидаемого ответа.</typeparam>
    /// <param name="url">Относительный адрес API.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Разобранный ответ.</returns>
    /// <exception cref="ApiException">Сервис вернул ошибку.</exception>
    public async Task<TResponse> PostAsync<TResponse>(string url, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url);

        return await SendAsync<TResponse>(request, cancellationToken);
    }

    /// <summary>
    /// Выполняет POST-запрос с JSON-телом и дополнительными заголовками.
    /// </summary>
    /// <typeparam name="TRequest">Тип тела запроса.</typeparam>
    /// <typeparam name="TResponse">Тип ожидаемого ответа.</typeparam>
    /// <param name="url">Относительный адрес API.</param>
    /// <param name="requestBody">Тело запроса.</param>
    /// <param name="headers">Дополнительные заголовки (например, <c>Idempotency-Key</c>).</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Разобранный ответ.</returns>
    /// <exception cref="ApiException">Сервис вернул ошибку.</exception>
    public async Task<TResponse> PostAsync<TRequest, TResponse>(
        string url,
        TRequest requestBody,
        IReadOnlyDictionary<string, string>? headers = null,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(requestBody, options: JsonOptions),
        };

        if (headers is not null)
        {
            foreach (var (name, value) in headers)
            {
                request.Headers.TryAddWithoutValidation(name, value);
            }
        }

        return await SendAsync<TResponse>(request, cancellationToken);
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var response = await http.SendAsync(request, cancellationToken);

        return await ReadAsync<T>(response, cancellationToken);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            var result = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);

            return result ?? throw new ApiException(response.StatusCode, null);
        }

        ApiProblem? problem = null;

        try
        {
            problem = await response.Content.ReadFromJsonAsync<ApiProblem>(JsonOptions, cancellationToken);
        }
        catch (JsonException)
        {
            // Ответ не в формате problem+json — покажем общий текст ошибки.
        }
        catch (NotSupportedException)
        {
            // Content-Type не JSON — покажем общий текст ошибки.
        }

        throw new ApiException(response.StatusCode, problem);
    }
}
