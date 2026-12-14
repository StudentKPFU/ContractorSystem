using Contracts.Events;
using DispatchService.Api.Authorization;
using DispatchService.Application.Abstractions;
using DispatchService.Application.WorkOrders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DispatchService.Api.Controllers;

/// <summary>
/// Карточка наряда для диспетчера организации.
/// </summary>
/// <param name="query">Чтение наряда.</param>
/// <param name="currentUser">Текущий пользователь запроса.</param>
[ApiController]
[Authorize(Roles = DispatchRoles.Dispatcher)]
[Route("api/v1/work-orders")]
public sealed class WorkOrdersController(
    IWorkOrderQuery query,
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
        if (currentUser.UserId is null)
        {
            return ProblemResult(
                StatusCodes.Status401Unauthorized,
                "Пользователь не определён",
                "В токене нет идентификатора пользователя: ожидается claim employeeId или sub.");
        }

        if (currentUser.OrganizationId is not { } organizationId || organizationId == Guid.Empty)
        {
            return ProblemResult(
                StatusCodes.Status403Forbidden,
                "Пользователь не привязан к организации",
                "В токене нет claim organizationId.");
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
