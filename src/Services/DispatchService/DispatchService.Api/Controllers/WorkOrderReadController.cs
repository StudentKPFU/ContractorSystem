using DispatchService.Api.Authorization;
using DispatchService.Api.Contracts;
using DispatchService.Application.Abstractions;
using DispatchService.Application.WorkOrders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DispatchService.Api.Controllers;

/// <summary>Ролевое чтение списков и карточки наряда.</summary>
/// <param name="readQuery">Read-модель нарядов.</param>
/// <param name="currentUser">Текущий пользователь запроса.</param>
[ApiController]
[Route("api/v1/work-orders")]
public sealed class WorkOrderReadController(
    IWorkOrderReadQuery readQuery,
    ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Список нарядов своей организации для Dispatcher.</summary>
    /// <param name="request">Фильтры и пагинация.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet]
    [Authorize(Roles = DispatchRoles.Dispatcher)]
    [ProducesResponseType(typeof(PagedResult<WorkOrderListItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDispatcherList(
        [FromQuery] WorkOrderListRequest request,
        CancellationToken cancellationToken)
    {
        if (ResolveActor(WorkOrderActorRole.Dispatcher, out var actor) is { } problem)
        {
            return problem;
        }

        try
        {
            var result = await readQuery.GetDispatcherListAsync(
                ToFilter(request),
                actor,
                cancellationToken);
            return Ok(result);
        }
        catch (WorkOrderValidationException exception)
        {
            return ProblemResult(StatusCodes.Status400BadRequest, "Некорректный фильтр", exception.Message);
        }
        catch (WorkOrderAccessDeniedException exception)
        {
            return ProblemResult(StatusCodes.Status403Forbidden, "Доступ запрещён", exception.Message);
        }
    }

    /// <summary>Счётчики вкладок очереди нарядов своей организации для Dispatcher.</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet("summary")]
    [Authorize(Roles = DispatchRoles.Dispatcher)]
    [ProducesResponseType(typeof(WorkOrderSummary), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDispatcherSummary(CancellationToken cancellationToken)
    {
        if (ResolveActor(WorkOrderActorRole.Dispatcher, out var actor) is { } problem)
        {
            return problem;
        }

        try
        {
            var result = await readQuery.GetDispatcherSummaryAsync(actor, cancellationToken);
            return Ok(result);
        }
        catch (WorkOrderValidationException exception)
        {
            return ProblemResult(StatusCodes.Status400BadRequest, "Некорректный запрос", exception.Message);
        }
        catch (WorkOrderAccessDeniedException exception)
        {
            return ProblemResult(StatusCodes.Status403Forbidden, "Доступ запрещён", exception.Message);
        }
    }

    /// <summary>Список собственных заданий Worker/Foreman.</summary>
    /// <param name="request">Фильтры и пагинация.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet("/api/v1/me/work-orders")]
    [Authorize(Roles = $"{DispatchRoles.Worker},{DispatchRoles.Foreman}")]
    [ProducesResponseType(typeof(PagedResult<MyWorkOrderListItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetMyList(
        [FromQuery] WorkOrderListRequest request,
        CancellationToken cancellationToken)
    {
        if (ResolveActor(WorkOrderActorRole.Worker, out var actor) is { } problem)
        {
            return problem;
        }

        try
        {
            var result = await readQuery.GetWorkerListAsync(
                ToFilter(request),
                actor,
                cancellationToken);
            return Ok(result);
        }
        catch (WorkOrderValidationException exception)
        {
            return ProblemResult(StatusCodes.Status400BadRequest, "Некорректный фильтр", exception.Message);
        }
        catch (WorkOrderAccessDeniedException exception)
        {
            return ProblemResult(StatusCodes.Status403Forbidden, "Доступ запрещён", exception.Message);
        }
    }

    /// <summary>Карточка наряда для ролей, имеющих доступ.</summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet("{workOrderId:guid}")]
    [Authorize(Roles = $"{DispatchRoles.Dispatcher},{DispatchRoles.Worker},{DispatchRoles.Foreman},{DispatchRoles.CityAdmin}")]
    [ProducesResponseType(typeof(WorkOrderView), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCard(Guid workOrderId, CancellationToken cancellationToken)
    {
        if (ResolveCardActor(out var actor) is { } problem)
        {
            return problem;
        }

        try
        {
            var result = await readQuery.GetCardAsync(workOrderId, actor, cancellationToken);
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
    }

    private ObjectResult? ResolveActor(WorkOrderActorRole role, out WorkOrderActor actor)
    {
        actor = default!;

        if (currentUser.UserId is not { } userId)
        {
            return ProblemResult(
                StatusCodes.Status401Unauthorized,
                "Пользователь не определён",
                "В токене нет идентификатора пользователя.");
        }

        var organizationId = currentUser.OrganizationId;
        if (role != WorkOrderActorRole.CityAdmin && organizationId is null)
        {
            return ProblemResult(
                StatusCodes.Status403Forbidden,
                "Пользователь не привязан к организации",
                "В токене нет claim organizationId.");
        }

        actor = new WorkOrderActor(userId, organizationId, role);
        return null;
    }

    private ObjectResult? ResolveCardActor(out WorkOrderActor actor)
    {
        actor = default!;

        if (currentUser.UserId is not { } userId)
        {
            return ProblemResult(
                StatusCodes.Status401Unauthorized,
                "Пользователь не определён",
                "В токене нет идентификатора пользователя.");
        }

        var role = currentUser.Roles.Contains(DispatchRoles.CityAdmin)
            ? WorkOrderActorRole.CityAdmin
            : currentUser.Roles.Contains(DispatchRoles.Dispatcher)
                ? WorkOrderActorRole.Dispatcher
                : WorkOrderActorRole.Worker;
        var organizationId = currentUser.OrganizationId;

        if (role != WorkOrderActorRole.CityAdmin && organizationId is null)
        {
            return ProblemResult(
                StatusCodes.Status403Forbidden,
                "Пользователь не привязан к организации",
                "В токене нет claim organizationId.");
        }

        actor = new WorkOrderActor(userId, organizationId, role);
        return null;
    }

    private static WorkOrderListFilter ToFilter(WorkOrderListRequest? request)
        => new(
            request?.Scope,
            request?.Status,
            request?.CategoryCode,
            request?.CityCode,
            request?.Overdue,
            request?.AssignmentState,
            request?.WorkerId,
            request?.TeamId,
            request?.CompletionStatus,
            request?.CreatedFrom,
            request?.CreatedTo,
            request?.Search,
            request?.ContractorId,
            request?.Page,
            request?.PageSize,
            request?.Sort,
            request?.Order);

    private ObjectResult ProblemResult(int statusCode, string title, string detail)
    {
        var result = Problem(detail: detail, statusCode: statusCode, title: title);
        return result;
    }
}
