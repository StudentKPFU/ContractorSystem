using Contracts.Common;
using Contracts.Events;
using DispatchService.Api.Authorization;
using DispatchService.Api.Contracts;
using DispatchService.Application.Abstractions;
using DispatchService.Application.ManualReviews;
using DispatchService.Application.WorkOrders;
using DispatchService.Domain.Reviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DispatchService.Api.Controllers;

/// <summary>Очередь и решения мэрии по ручным разборам.</summary>
/// <param name="readQuery">Чтение очереди и карточек.</param>
/// <param name="service">Применение решений.</param>
/// <param name="currentUser">Текущий пользователь запроса.</param>
[ApiController]
[Authorize(Roles = DispatchRoles.CityAdmin)]
[Route("api/v1/city/manual-reviews")]
public sealed class CityManualReviewsController(
    IManualReviewReadQuery readQuery,
    ManualReviewService service,
    ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Возвращает очередь ручных разборов.</summary>
    /// <param name="request">Фильтры и пагинация.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ManualReviewListItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetList(
        [FromQuery] ManualReviewListRequest request,
        CancellationToken cancellationToken)
    {
        ManualReviewStatus? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!Enum.TryParse<ManualReviewStatus>(request.Status, ignoreCase: true, out var parsedStatus))
            {
                return ProblemResult(StatusCodes.Status400BadRequest, "Некорректный статус", "Неизвестный статус разбора.");
            }

            status = parsedStatus;
        }

        ManualReviewKind? kind = null;
        if (!string.IsNullOrWhiteSpace(request.Kind))
        {
            if (!Enum.TryParse<ManualReviewKind>(request.Kind, ignoreCase: true, out var parsedKind))
            {
                return ProblemResult(StatusCodes.Status400BadRequest, "Некорректный вид", "Неизвестный вид разбора.");
            }

            kind = parsedKind;
        }

        try
        {
            var result = await readQuery.GetListAsync(
                new ManualReviewFilter(status, kind, request.Page, request.PageSize),
                cancellationToken);
            return Ok(result);
        }
        catch (ManualReviewValidationException exception)
        {
            return ProblemResult(StatusCodes.Status400BadRequest, "Некорректный запрос", exception.Message);
        }
    }

    /// <summary>Возвращает карточку ручного разбора.</summary>
    /// <param name="manualReviewId">Идентификатор разбора.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet("{manualReviewId:guid}")]
    [ProducesResponseType(typeof(ManualReviewView), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid manualReviewId, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await readQuery.GetAsync(manualReviewId, cancellationToken));
        }
        catch (ManualReviewNotFoundException exception)
        {
            return ProblemResult(StatusCodes.Status404NotFound, "Разбор не найден", exception.Message);
        }
    }

    /// <summary>Принимает решение мэрии по ручному разбору.</summary>
    /// <param name="manualReviewId">Идентификатор разбора.</param>
    /// <param name="request">Решение и его обоснование.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{manualReviewId:guid}/decide")]
    [ProducesResponseType(typeof(ManualReviewDecisionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Decide(
        Guid manualReviewId,
        [FromBody] DecideManualReviewRequest? request,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } actorId)
        {
            return ProblemResult(StatusCodes.Status401Unauthorized, "Пользователь не определён", "В токене нет идентификатора пользователя.");
        }

        if (request is null
            || string.IsNullOrWhiteSpace(request.Decision)
            || !Enum.TryParse<ManualReviewDecision>(request.Decision, ignoreCase: false, out var decision)
            || string.IsNullOrWhiteSpace(request.Reason))
        {
            return ProblemResult(
                StatusCodes.Status400BadRequest,
                "Некорректный запрос",
                "Нужно передать допустимое решение и непустое обоснование.");
        }

        try
        {
            var result = await service.DecideAsync(
                new DecideManualReviewCommand(
                    manualReviewId,
                    decision,
                    request.Reason,
                    request.NewContractorId,
                    actorId,
                    CorrelationContext.Current ?? Guid.CreateVersion7()),
                cancellationToken);
            return Ok(result);
        }
        catch (ManualReviewNotFoundException exception)
        {
            return ProblemResult(StatusCodes.Status404NotFound, "Разбор не найден", exception.Message);
        }
        catch (ManualReviewValidationException exception)
        {
            return ProblemResult(StatusCodes.Status400BadRequest, "Некорректное решение", exception.Message);
        }
        catch (ManualReviewStateConflictException exception)
        {
            return ProblemResult(StatusCodes.Status409Conflict, "Состояние разбора изменилось", exception.Message);
        }
    }

    private ObjectResult ProblemResult(int statusCode, string title, string detail)
        => Problem(detail: detail, statusCode: statusCode, title: title);
}
