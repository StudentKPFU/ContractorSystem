using FileStorageService.Application.Abstractions;
using FileStorageService.Application.Attachments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FileStorageService.Api.Controllers;

/// <summary>
/// Просмотр вложений: выдача временной ссылки на GET напрямую в объектное хранилище.
/// </summary>
/// <param name="handler">Выдача ссылки с проверкой прав.</param>
/// <param name="currentUser">Текущий пользователь из JWT.</param>
[ApiController]
[Authorize]
[Route("api/v1/attachments")]
public sealed class AttachmentsController(
    IAttachmentUrlHandler handler,
    ICurrentUser currentUser) : ControllerBase
{
    /// <summary>
    /// Возвращает подписанный URL для просмотра вложения.
    /// </summary>
    /// <param name="attachmentId">Идентификатор вложения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Ссылка и момент её истечения.</returns>
    [HttpGet("{attachmentId:guid}/url")]
    [ProducesResponseType(typeof(AttachmentUrlResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUrl(
        Guid attachmentId,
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
            var result = await handler.HandleAsync(attachmentId, cancellationToken);

            return Ok(result);
        }
        catch (AttachmentNotFoundException exception)
        {
            return Problem(
                title: "Вложение не найдено",
                detail: exception.Message,
                statusCode: StatusCodes.Status404NotFound);
        }
    }
}
