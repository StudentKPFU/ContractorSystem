using Contracts.Events;

namespace FileStorageService.Api.Middleware;

/// <summary>
/// Сквозная корреляция запроса: берёт <c>X-Correlation-Id</c> или создаёт новый,
/// открывает <see cref="CorrelationContext"/> и возвращает идентификатор в ответе.
/// </summary>
/// <param name="next">Следующий middleware.</param>
public sealed class CorrelationMiddleware(RequestDelegate next)
{
    /// <summary>Имя заголовка корреляции.</summary>
    public const string HeaderName = "X-Correlation-Id";

    /// <summary>Обрабатывает запрос.</summary>
    /// <param name="context">Контекст HTTP.</param>
    public async Task InvokeAsync(HttpContext context)
    {
        var header = context.Request.Headers[HeaderName].ToString();
        var correlationId = Guid.TryParse(header, out var parsed) ? parsed : Guid.CreateVersion7();

        context.Response.Headers[HeaderName] = correlationId.ToString();

        using var scope = CorrelationContext.BeginScope(correlationId);

        await next(context);
    }
}
