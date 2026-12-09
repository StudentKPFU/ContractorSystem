using FileStorageService.Api.Contracts;
using FileStorageService.Application.Abstractions;
using FileStorageService.Application.Uploads;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FileStorageService.Api.Controllers;

/// <summary>
/// Загрузка вложений: выдача временной ссылки на PUT напрямую в объектное хранилище.
/// </summary>
/// <remarks>
/// Клиент не отправляет файл через сервис: он получает подписанную ссылку, загружает байты
/// в MinIO и затем подтверждает загрузку отдельным запросом.
/// </remarks>
/// <param name="handler">Выдача сессии загрузки.</param>
/// <param name="confirmHandler">Подтверждение загрузки.</param>
/// <param name="currentUser">Текущий пользователь из JWT.</param>
[ApiController]
[Authorize]
[Route("api/v1/uploads")]
public sealed class UploadsController(
    ICreateUploadHandler handler,
    IConfirmUploadHandler confirmHandler,
    ICurrentUser currentUser) : ControllerBase
{
    /// <summary>
    /// Создаёт сессию загрузки и возвращает подписанный URL.
    /// </summary>
    /// <param name="request">Заявленные параметры файла.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Идентификатор сессии и ссылка для PUT.</returns>
    [HttpPost]
    [ProducesResponseType(typeof(CreateUploadResult), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreateUploadRequest request,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId == Guid.Empty)
        {
            return Problem(
                title: "Пользователь не определён",
                detail: "В токене нет идентификатора пользователя: ожидается claim sub или employeeId.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        try
        {
            var result = await handler.HandleAsync(
                new CreateUploadCommand(request.Kind, request.ContentType, request.SizeBytes),
                cancellationToken);

            return Created($"/api/v1/uploads/{result.UploadSessionId}", result);
        }
        catch (InvalidUploadRequestException exception)
        {
            return Problem(
                title: "Некорректный запрос загрузки",
                detail: exception.Message,
                statusCode: StatusCodes.Status400BadRequest);
        }
        catch (UploadQuotaExceededException exception)
        {
            return Problem(
                title: "Превышена квота загрузок",
                detail: exception.Message,
                statusCode: StatusCodes.Status409Conflict);
        }
    }

    /// <summary>
    /// Подтверждает загрузку: проверяет объект в хранилище и переводит сессию во вложение.
    /// </summary>
    /// <param name="uploadSessionId">Идентификатор сессии загрузки.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Параметры доступного вложения.</returns>
    [HttpPost("{uploadSessionId:guid}/confirm")]
    [ProducesResponseType(typeof(ConfirmUploadResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Confirm(
        Guid uploadSessionId,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId == Guid.Empty)
        {
            return Problem(
                title: "Пользователь не определён",
                detail: "В токене нет идентификатора пользователя: ожидается claim sub или employeeId.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        try
        {
            var result = await confirmHandler.HandleAsync(uploadSessionId, cancellationToken);

            return Ok(result);
        }
        catch (UploadSessionNotFoundException exception)
        {
            return Problem(
                title: "Сессия загрузки не найдена",
                detail: exception.Message,
                statusCode: StatusCodes.Status404NotFound);
        }
        catch (UploadSessionExpiredException exception)
        {
            return Problem(
                title: "Срок действия ссылки истёк",
                detail: exception.Message,
                statusCode: StatusCodes.Status410Gone);
        }
        catch (UploadNotCompletedException exception)
        {
            return Problem(
                title: "Файл не загружен",
                detail: exception.Message,
                statusCode: StatusCodes.Status409Conflict);
        }
        catch (UploadMismatchException exception)
        {
            return Problem(
                title: "Файл не прошёл проверку",
                detail: exception.Message,
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }
    }
}
