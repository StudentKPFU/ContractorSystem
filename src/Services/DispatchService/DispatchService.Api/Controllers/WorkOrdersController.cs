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
/// Карточка наряда для диспетчера организации.
/// </summary>
/// <param name="query">Чтение наряда.</param>
/// <param name="sender">Отправка команд.</param>
/// <param name="currentUser">Текущий пользователь запроса.</param>
[ApiController]
[Authorize(Roles = DispatchRoles.Dispatcher)]
[Route("api/v1/work-orders")]
public sealed class WorkOrdersController(
    IWorkOrderQuery query,
    ISender sender,
    ICurrentUser currentUser) : ControllerBase
{
    /// <summary>
    /// Возвращает наряд, принадлежащий организации из токена.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet("{workOrderId:guid}")]
    [ProducesResponseType(typeof(WorkOrderView), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid workOrderId, CancellationToken cancellationToken)
    {
        if (RequireUserAndOrganization(out _, out var organizationId) is { } problem)
        {
            return problem;
        }

        try
        {
            var workOrder = await query.GetAsync(workOrderId, organizationId, cancellationToken);

            return Ok(workOrder);
        }
        catch (WorkOrderNotFoundException exception)
        {
            return ProblemResult(StatusCodes.Status404NotFound, "Наряд не найден", exception.Message);
        }
        catch (WorkOrderAccessDeniedException exception)
        {
            return ProblemResult(StatusCodes.Status403Forbidden, "Наряд недоступен", exception.Message);
        }
    }

    /// <summary>
    /// Принимает наряд организацией. Повторный accept идемпотентен.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{workOrderId:guid}/accept")]
    [ProducesResponseType(typeof(WorkOrderView), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Accept(Guid workOrderId, CancellationToken cancellationToken)
    {
        if (RequireUserAndOrganization(out var actorId, out var organizationId) is { } problem)
        {
            return problem;
        }

        try
        {
            var result = await sender.Send(
                new AcceptWorkOrderCommand(
                    workOrderId,
                    actorId,
                    organizationId,
                    DispatchRoles.Dispatcher,
                    CorrelationContext.Current ?? Guid.CreateVersion7()),
                cancellationToken);

            return Ok(result);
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
    /// Отклоняет наряд организацией и переводит его в ручной разбор.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="request">Причина отказа.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{workOrderId:guid}/reject")]
    [ProducesResponseType(typeof(WorkOrderView), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reject(
        Guid workOrderId,
        [FromBody] RejectWorkOrderRequest? request,
        CancellationToken cancellationToken)
    {
        if (RequireUserAndOrganization(out var actorId, out var organizationId) is { } problem)
        {
            return problem;
        }

        if (request is null || string.IsNullOrWhiteSpace(request.Reason))
        {
            return ProblemResult(
                StatusCodes.Status400BadRequest,
                "Причина отказа не указана",
                "Для отклонения наряда необходимо передать непустую причину.");
        }

        try
        {
            var result = await sender.Send(
                new RejectWorkOrderCommand(
                    workOrderId,
                    actorId,
                    organizationId,
                    DispatchRoles.Dispatcher,
                    request.Reason.Trim(),
                    CorrelationContext.Current ?? Guid.CreateVersion7()),
                cancellationToken);

            return Ok(result);
        }
        catch (WorkOrderValidationException exception)
        {
            return ProblemResult(StatusCodes.Status400BadRequest, "Некорректный запрос", exception.Message);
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
    /// Назначает наряд одному исполнителю организации.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="request">Исполнитель.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{workOrderId:guid}/assignments/worker")]
    [ProducesResponseType(typeof(WorkOrderView), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AssignToWorker(
        Guid workOrderId,
        [FromBody] AssignWorkOrderToWorkerRequest? request,
        CancellationToken cancellationToken)
    {
        if (RequireUserAndOrganization(out var actorId, out var organizationId) is { } problem)
        {
            return problem;
        }

        if (request?.WorkerId is not { } workerId || workerId == Guid.Empty)
        {
            return ProblemResult(
                StatusCodes.Status400BadRequest,
                "Исполнитель не указан",
                "Для назначения необходимо передать идентификатор исполнителя.");
        }

        try
        {
            var result = await sender.Send(
                new AssignWorkOrderToWorkerCommand(
                    workOrderId,
                    actorId,
                    organizationId,
                    DispatchRoles.Dispatcher,
                    workerId,
                    CorrelationContext.Current ?? Guid.CreateVersion7()),
                cancellationToken);

            return Ok(result);
        }
        catch (WorkOrderValidationException exception)
        {
            return ProblemResult(StatusCodes.Status422UnprocessableEntity, "Назначение не выполнено", exception.Message);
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
    /// Назначает наряд части бригады или всей бригаде с выбранным главным.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="request">Бригада, состав и главный.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{workOrderId:guid}/assignments/team-members")]
    [ProducesResponseType(typeof(WorkOrderView), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AssignToTeamMembers(
        Guid workOrderId,
        [FromBody] AssignWorkOrderToTeamMembersRequest? request,
        CancellationToken cancellationToken)
    {
        if (RequireUserAndOrganization(out var actorId, out var organizationId) is { } problem)
        {
            return problem;
        }

        if (request?.TeamId is not { } teamId || teamId == Guid.Empty
            || request.LeadWorkerId is not { } leadWorkerId || leadWorkerId == Guid.Empty)
        {
            return ProblemResult(
                StatusCodes.Status400BadRequest,
                "Не указаны бригада или главный",
                "Для назначения необходимо передать бригаду, состав и главного.");
        }

        try
        {
            var result = await sender.Send(
                new AssignWorkOrderToTeamMembersCommand(
                    workOrderId,
                    actorId,
                    organizationId,
                    DispatchRoles.Dispatcher,
                    teamId,
                    request.WorkerIds ?? [],
                    leadWorkerId,
                    CorrelationContext.Current ?? Guid.CreateVersion7()),
                cancellationToken);

            return Ok(result);
        }
        catch (WorkOrderValidationException exception)
        {
            return ProblemResult(StatusCodes.Status422UnprocessableEntity, "Назначение не выполнено", exception.Message);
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
    /// Назначает наряд всей бригаде со штатным бригадиром.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="request">Бригада.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{workOrderId:guid}/assignments/whole-crew")]
    [ProducesResponseType(typeof(WorkOrderView), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AssignToWholeCrew(
        Guid workOrderId,
        [FromBody] AssignWorkOrderToWholeCrewRequest? request,
        CancellationToken cancellationToken)
    {
        if (RequireUserAndOrganization(out var actorId, out var organizationId) is { } problem)
        {
            return problem;
        }

        if (request?.TeamId is not { } teamId || teamId == Guid.Empty)
        {
            return ProblemResult(
                StatusCodes.Status400BadRequest,
                "Не указана бригада",
                "Для назначения необходимо передать идентификатор бригады.");
        }

        try
        {
            var result = await sender.Send(
                new AssignWorkOrderToWholeCrewCommand(
                    workOrderId,
                    actorId,
                    organizationId,
                    DispatchRoles.Dispatcher,
                    teamId,
                    CorrelationContext.Current ?? Guid.CreateVersion7()),
                cancellationToken);

            return Ok(result);
        }
        catch (WorkOrderValidationException exception)
        {
            return ProblemResult(StatusCodes.Status422UnprocessableEntity, "Назначение не выполнено", exception.Message);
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
    /// Переназначает наряд другому исполнителю организации.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="request">Новый исполнитель.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{workOrderId:guid}/assignments/reassign/worker")]
    [ProducesResponseType(typeof(WorkOrderView), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ReassignToWorker(
        Guid workOrderId,
        [FromBody] AssignWorkOrderToWorkerRequest? request,
        CancellationToken cancellationToken)
    {
        if (RequireUserAndOrganization(out var actorId, out var organizationId) is { } problem)
        {
            return problem;
        }

        if (request?.WorkerId is not { } workerId || workerId == Guid.Empty)
        {
            return ProblemResult(
                StatusCodes.Status400BadRequest,
                "Исполнитель не указан",
                "Для переназначения необходимо передать идентификатор исполнителя.");
        }

        try
        {
            var result = await sender.Send(
                new ReassignWorkOrderToWorkerCommand(
                    workOrderId,
                    actorId,
                    organizationId,
                    DispatchRoles.Dispatcher,
                    workerId,
                    CorrelationContext.Current ?? Guid.CreateVersion7()),
                cancellationToken);

            return Ok(result);
        }
        catch (WorkOrderValidationException exception)
        {
            return ProblemResult(StatusCodes.Status422UnprocessableEntity, "Переназначение не выполнено", exception.Message);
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
    /// Переназначает наряд на часть бригады с новым главным.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="request">Новая бригада, состав и главный.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{workOrderId:guid}/assignments/reassign/team-members")]
    [ProducesResponseType(typeof(WorkOrderView), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ReassignToTeamMembers(
        Guid workOrderId,
        [FromBody] AssignWorkOrderToTeamMembersRequest? request,
        CancellationToken cancellationToken)
    {
        if (RequireUserAndOrganization(out var actorId, out var organizationId) is { } problem)
        {
            return problem;
        }

        if (request?.TeamId is not { } teamId || teamId == Guid.Empty
            || request.LeadWorkerId is not { } leadWorkerId || leadWorkerId == Guid.Empty)
        {
            return ProblemResult(
                StatusCodes.Status400BadRequest,
                "Не указаны бригада или главный",
                "Для переназначения необходимо передать бригаду, состав и главного.");
        }

        try
        {
            var result = await sender.Send(
                new ReassignWorkOrderToTeamMembersCommand(
                    workOrderId,
                    actorId,
                    organizationId,
                    DispatchRoles.Dispatcher,
                    teamId,
                    request.WorkerIds ?? [],
                    leadWorkerId,
                    CorrelationContext.Current ?? Guid.CreateVersion7()),
                cancellationToken);

            return Ok(result);
        }
        catch (WorkOrderValidationException exception)
        {
            return ProblemResult(StatusCodes.Status422UnprocessableEntity, "Переназначение не выполнено", exception.Message);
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
    /// Переназначает наряд на всю бригаду со штатным бригадиром.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="request">Новая бригада.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{workOrderId:guid}/assignments/reassign/whole-crew")]
    [ProducesResponseType(typeof(WorkOrderView), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ReassignToWholeCrew(
        Guid workOrderId,
        [FromBody] AssignWorkOrderToWholeCrewRequest? request,
        CancellationToken cancellationToken)
    {
        if (RequireUserAndOrganization(out var actorId, out var organizationId) is { } problem)
        {
            return problem;
        }

        if (request?.TeamId is not { } teamId || teamId == Guid.Empty)
        {
            return ProblemResult(
                StatusCodes.Status400BadRequest,
                "Не указана бригада",
                "Для переназначения необходимо передать идентификатор бригады.");
        }

        try
        {
            var result = await sender.Send(
                new ReassignWorkOrderToWholeCrewCommand(
                    workOrderId,
                    actorId,
                    organizationId,
                    DispatchRoles.Dispatcher,
                    teamId,
                    CorrelationContext.Current ?? Guid.CreateVersion7()),
                cancellationToken);

            return Ok(result);
        }
        catch (WorkOrderValidationException exception)
        {
            return ProblemResult(StatusCodes.Status422UnprocessableEntity, "Переназначение не выполнено", exception.Message);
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
    /// Принимает отчёт о выполнении: закрывает наряд и запускает решение жителей.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="completionId">Идентификатор отчёта.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{workOrderId:guid}/completions/{completionId:guid}/accept")]
    [ProducesResponseType(typeof(WorkOrderView), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AcceptCompletion(
        Guid workOrderId,
        Guid completionId,
        CancellationToken cancellationToken)
    {
        if (RequireUserAndOrganization(out var actorId, out var organizationId) is { } problem)
        {
            return problem;
        }

        try
        {
            var result = await sender.Send(
                new AcceptWorkCompletionCommand(
                    workOrderId,
                    completionId,
                    actorId,
                    organizationId,
                    DispatchRoles.Dispatcher,
                    CorrelationContext.Current ?? Guid.CreateVersion7()),
                cancellationToken);

            return Ok(result);
        }
        catch (WorkOrderCompletionNotFoundException exception)
        {
            return ProblemResult(StatusCodes.Status404NotFound, "Отчёт не найден", exception.Message);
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
    /// Отклоняет отчёт о выполнении: возвращает наряд в работу с комментарием.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="completionId">Идентификатор отчёта.</param>
    /// <param name="request">Причина отклонения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{workOrderId:guid}/completions/{completionId:guid}/reject")]
    [ProducesResponseType(typeof(WorkOrderView), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RejectCompletion(
        Guid workOrderId,
        Guid completionId,
        [FromBody] RejectWorkCompletionRequest? request,
        CancellationToken cancellationToken)
    {
        if (RequireUserAndOrganization(out var actorId, out var organizationId) is { } problem)
        {
            return problem;
        }

        if (request is null || string.IsNullOrWhiteSpace(request.Comment))
        {
            return ProblemResult(
                StatusCodes.Status400BadRequest,
                "Причина отклонения обязательна",
                "Для отклонения отчёта необходимо передать непустой комментарий.");
        }

        try
        {
            var result = await sender.Send(
                new RejectWorkCompletionCommand(
                    workOrderId,
                    completionId,
                    actorId,
                    organizationId,
                    DispatchRoles.Dispatcher,
                    request.Comment.Trim(),
                    CorrelationContext.Current ?? Guid.CreateVersion7()),
                cancellationToken);

            return Ok(result);
        }
        catch (WorkOrderCompletionNotFoundException exception)
        {
            return ProblemResult(StatusCodes.Status404NotFound, "Отчёт не найден", exception.Message);
        }
        catch (WorkOrderNotFoundException exception)
        {
            return ProblemResult(StatusCodes.Status404NotFound, "Наряд не найден", exception.Message);
        }
        catch (WorkOrderValidationException exception)
        {
            return ProblemResult(StatusCodes.Status400BadRequest, "Отчёт не отклонён", exception.Message);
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
