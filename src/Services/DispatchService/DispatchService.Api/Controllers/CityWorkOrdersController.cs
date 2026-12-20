using DispatchService.Api.Authorization;
using DispatchService.Api.Contracts;
using DispatchService.Application.Abstractions;
using DispatchService.Application.WorkOrders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DispatchService.Api.Controllers;

/// <summary>Read-only список всех нарядов для CityAdmin.</summary>
/// <param name="readQuery">Read-модель нарядов.</param>
/// <param name="currentUser">Текущий пользователь запроса.</param>
[ApiController]
[Authorize(Roles = DispatchRoles.CityAdmin)]
[Route("api/v1/city/work-orders")]
public sealed class CityWorkOrdersController(
    IWorkOrderReadQuery readQuery,
    ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Список всех нарядов всех организаций.</summary>
    /// <param name="request">Фильтры и пагинация.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<WorkOrderListItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetList(
        [FromQuery] WorkOrderListRequest request,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return ProblemResult(
                StatusCodes.Status401Unauthorized,
                "Пользователь не определён",
                "В токене нет идентификатора пользователя.");
        }

        var actor = new WorkOrderActor(
            userId,
            currentUser.OrganizationId,
            WorkOrderActorRole.CityAdmin);

        try
        {
            var result = await readQuery.GetCityAdminListAsync(
                ToFilter(request),
                actor,
                cancellationToken);
            return Ok(result);
        }
        catch (WorkOrderValidationException exception)
        {
            return ProblemResult(StatusCodes.Status400BadRequest, "Некорректный фильтр", exception.Message);
        }
    }

    /// <summary>Возвращает карточку любого наряда для администрации города.</summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet("{workOrderId:guid}")]
    [ProducesResponseType(typeof(WorkOrderView), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCard(Guid workOrderId, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return ProblemResult(
                StatusCodes.Status401Unauthorized,
                "Пользователь не определён",
                "В токене нет идентификатора пользователя.");
        }

        var actor = new WorkOrderActor(
            userId,
            currentUser.OrganizationId,
            WorkOrderActorRole.CityAdmin);

        try
        {
            return Ok(await readQuery.GetCardAsync(workOrderId, actor, cancellationToken));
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
        => Problem(detail: detail, statusCode: statusCode, title: title);
}
