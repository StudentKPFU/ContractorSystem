using System.Net;

namespace ContractorSystem.Web.Services;

/// <summary>
/// Ошибка вызова API с разобранным <c>problem+json</c>.
/// </summary>
public sealed class ApiException(HttpStatusCode statusCode, ApiProblem? problem)
    : Exception(problem?.ToUserMessage() ?? "Запрос не выполнен.")
{
    /// <summary>HTTP-статус ответа.</summary>
    public HttpStatusCode StatusCode { get; } = statusCode;

    /// <summary>Разобранное тело ошибки; <c>null</c>, если ответ не в формате <c>problem+json</c>.</summary>
    public ApiProblem? Problem { get; } = problem;
}
