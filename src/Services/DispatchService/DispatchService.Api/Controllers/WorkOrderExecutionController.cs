using Contracts.Events;
using DispatchService.Api.Authorization;
using DispatchService.Api.Contracts;
using DispatchService.Application.Abstractions;
using DispatchService.Application.WorkOrders;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DispatchService.Api.Controllers;

/// <summary>
/// Действия исполнителей по наряду: начало работ и отчёт о выполнении.
/// </summary>
/// <param name="sender">Отправка команд.</param>
/// <param name="currentUser">Текущий пользователь запроса.</param>
[ApiController]
[Authorize(Roles = $"{DispatchRoles.Worker},{DispatchRoles.Foreman}")]
[Route("api/v1/work-orders")]
public sealed class WorkOrderExecutionController(
    ISender sender,
    ICurrentUser currentUser) : ControllerBase
{
    private const int MaxAttachments = 20;

    /// <summary>
    /// Начинает работы по наряду.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{workOrderId:guid}/start")]
    [ProducesResponseType(typeof(WorkOrderStateResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Start(
        Guid workOrderId,
        CancellationToken cancellationToken)
    {
        if (RequireUserAndOrganization(out var actorId, out var organizationId) is { } problem)
        {
            return problem;
        }

        try
        {
            var result = await sender.Send(
                new StartWorkCommand(
                    workOrderId,
                    actorId,
                    organizationId,
                    ResolveActorRole(),
                    CorrelationContext.Current ?? Guid.CreateVersion7()),
                cancellationToken);

            return Ok(result);
        }
        catch (WorkOrderActorNotAssignedException exception)
        {
            return ProblemResult(StatusCodes.Status403Forbidden, "Наряд недоступен", exception.Message);
        }
        catch (WorkOrderNotFoundException exception)
        {
            return ProblemResult(StatusCodes.Status404NotFound, "Наряд не найден", exception.Message);
        }
        catch (WorkOrderAccessDeniedException exception)
        {
            return ProblemResult(StatusCodes.Status403Forbidden, "Наряд недоступен", exception.Message);
        }
        catch (WorkOrderStateConflictException exception)
        {
            return ProblemResult(StatusCodes.Status409Conflict, "Состояние наряда изменилось", exception.Message);
        }
    }

    /// <summary>
    /// Отправляет отчёт о выполнении работ.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="request">Вложения и комментарий.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{workOrderId:guid}/completions")]
    [ProducesResponseType(typeof(WorkOrderCompletionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SubmitCompletion(
        Guid workOrderId,
        [FromBody] SubmitWorkCompletionRequest? request,
        CancellationToken cancellationToken)
    {
        if (RequireUserAndOrganization(out var actorId, out var organizationId) is { } problem)
        {
            return problem;
        }

        if (request is null)
        {
            return ProblemResult(
                StatusCodes.Status400BadRequest,
                "Отчёт не передан",
                "Для отправки отчёта необходимо передать тело запроса.");
        }

        var attachmentIds = request.AttachmentIds ?? [];
        if (attachmentIds.Count > MaxAttachments)
        {
            return ProblemResult(
                StatusCodes.Status400BadRequest,
                "Слишком много вложений",
                $"Допустимо не больше {MaxAttachments} вложений.");
        }

        try
        {
            var result = await sender.Send(
                new SubmitWorkCompletionCommand(
                    workOrderId,
                    actorId,
                    organizationId,
                    ResolveActorRole(),
                    attachmentIds,
                    request.Note,
                    CorrelationContext.Current ?? Guid.CreateVersion7()),
                cancellationToken);

            return Ok(result);
        }
        catch (WorkOrderValidationException exception)
        {
            return ProblemResult(StatusCodes.Status422UnprocessableEntity, "Отчёт не принят", exception.Message);
        }
        catch (WorkOrderActorNotAssignedException exception)
        {
            return ProblemResult(StatusCodes.Status403Forbidden, "Наряд недоступен", exception.Message);
        }
        catch (WorkOrderCompletionNotAllowedException exception)
        {
            return ProblemResult(StatusCodes.Status403Forbidden, "Отчёт недоступен", exception.Message);
        }
        catch (WorkOrderNotFoundException exception)
        {
            return ProblemResult(StatusCodes.Status404NotFound, "Наряд не найден", exception.Message);
        }
        catch (WorkOrderAccessDeniedException exception)
        {
            return ProblemResult(StatusCodes.Status403Forbidden, "Наряд недоступен", exception.Message);
        }
        catch (WorkOrderStateConflictException exception)
        {
            return ProblemResult(StatusCodes.Status409Conflict, "Состояние наряда изменилось", exception.Message);
        }
    }

    private string ResolveActorRole()
        => currentUser.Roles.Contains(DispatchRoles.Foreman, StringComparer.OrdinalIgnoreCase)
            ? DispatchRoles.Foreman
            : DispatchRoles.Worker;

    private ObjectResult? RequireUserAndOrganization(out Guid actorId, out Guid organizationId)
    {
        actorId = Guid.Empty;
        organizationId = Guid.Empty;

        if (currentUser.UserId is not { } userId)
        {
            return ProblemResult(
                StatusCodes.Status401Unauthorized,
                "Пользователь не определён",
                "В токене нет идентификатора пользователя: ожидается claim employeeId или sub.");
        }

        if (currentUser.OrganizationId is not { } organization || organization == Guid.Empty)
        {
            return ProblemResult(
                StatusCodes.Status403Forbidden,
                "Пользователь не привязан к организации",
                "В токене нет claim organizationId.");
        }

        actorId = userId;
        organizationId = organization;
        return null;
    }

    private ObjectResult ProblemResult(int statusCode, string title, string detail)
    {
        var result = Problem(detail: detail, statusCode: statusCode, title: title);

        if (result.Value is ProblemDetails problem)
        {
            problem.Extensions["correlationId"] = CorrelationContext.Current;
        }

        return result;
    }
}
