using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApiGateway.Controllers;

/// <summary>
/// Ответ на несуществующие API-методы: <c>problem+json</c> вместо HTML-оболочки клиента.
/// </summary>
[ApiController]
[AllowAnonymous]
public sealed class ApiFallbackController : ControllerBase
{
    /// <summary>
    /// Возвращает 401 для анонимного запроса и 404 для аутентифицированного.
    /// </summary>
    /// <param name="path">Неизвестный путь после <c>/api/</c>.</param>
    [Route("api/{**path}")]
    [AcceptVerbs("GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS")]
    public IActionResult Handle(string path)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Problem(
                title: "Требуется вход",
                detail: "Пользователь не аутентифицирован.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        return Problem(
            title: "Ресурс не найден",
            detail: $"Запрошенный API-метод не существует: /api/{path}.",
            statusCode: StatusCodes.Status404NotFound);
    }
}
