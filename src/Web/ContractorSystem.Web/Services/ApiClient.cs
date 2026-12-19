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
        using var response = await http.GetAsync(url, cancellationToken);

        return await ReadAsync<T>(response, cancellationToken);
    }

    /// <summary>
    /// Выполняет POST-запрос с JSON-телом.
    /// </summary>
    /// <typeparam name="TRequest">Тип тела запроса.</typeparam>
    /// <typeparam name="TResponse">Тип ожидаемого ответа.</typeparam>
    /// <param name="url">Относительный адрес API.</param>
    /// <param name="request">Тело запроса.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Разобранный ответ.</returns>
    /// <exception cref="ApiException">Сервис вернул ошибку.</exception>
    public async Task<TResponse> PostAsync<TRequest, TResponse>(
        string url,
        TRequest request,
        CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync(url, request, JsonOptions, cancellationToken);

        return await ReadAsync<TResponse>(response, cancellationToken);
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
