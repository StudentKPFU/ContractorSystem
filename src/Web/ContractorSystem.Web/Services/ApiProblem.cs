using System.Text.Json.Serialization;

namespace ContractorSystem.Web.Services;

/// <summary>
/// Ответ об ошибке в формате <c>application/problem+json</c>.
/// </summary>
public sealed record ApiProblem
{
    /// <summary>Краткий заголовок ошибки.</summary>
    [JsonPropertyName("title")]
    public string? Title { get; init; }

    /// <summary>Подробное описание ошибки.</summary>
    [JsonPropertyName("detail")]
    public string? Detail { get; init; }

    /// <summary>HTTP-статус.</summary>
    [JsonPropertyName("status")]
    public int? Status { get; init; }

    /// <summary>Идентификатор корреляции запроса.</summary>
    [JsonPropertyName("correlationId")]
    public string? CorrelationId { get; init; }

    /// <summary>Ошибки валидации по полям.</summary>
    [JsonPropertyName("errors")]
    public IReadOnlyDictionary<string, string[]>? Errors { get; init; }

    /// <summary>
    /// Собирает текст ошибки для показа пользователю.
    /// </summary>
    /// <returns>Заголовок, описание, ошибки полей и код обращения.</returns>
    public string ToUserMessage()
    {
        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(Title))
        {
            parts.Add(Title);
        }

        if (!string.IsNullOrWhiteSpace(Detail))
        {
            parts.Add(Detail);
        }

        if (Errors is not null)
        {
            foreach (var messages in Errors.Values)
            {
                parts.AddRange(messages.Where(message => !string.IsNullOrWhiteSpace(message)));
            }
        }

        if (parts.Count == 0)
        {
            parts.Add("Запрос не выполнен.");
        }

        if (!string.IsNullOrWhiteSpace(CorrelationId))
        {
            parts.Add($"Код обращения: {CorrelationId}");
        }

        return string.Join(" ", parts);
    }
}
