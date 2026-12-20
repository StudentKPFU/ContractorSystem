using DispatchService.Api.Authorization;
using DispatchService.Application.Abstractions;
using DispatchService.Application.Assignments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DispatchService.Api.Controllers;

/// <summary>Варианты назначения исполнителей и бригад для диспетчера организации.</summary>
/// <param name="roster">Чтение проекций сотрудников и бригад.</param>
/// <param name="currentUser">Текущий пользователь запроса.</param>
[ApiController]
[Route("api/v1/assignment-options")]
public sealed class AssignmentOptionsController(
    IAssigneeRosterQuery roster,
    ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Возвращает доступных исполнителей и бригады организации диспетчера.</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet]
    [Authorize(Roles = DispatchRoles.Dispatcher)]
    [ProducesResponseType(typeof(AssignmentOptions), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
        {
            return Problem(
                detail: "В токене нет идентификатора пользователя: ожидается claim employeeId или sub.",
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Пользователь не определён");
        }

        if (currentUser.OrganizationId is not { } organizationId || organizationId == Guid.Empty)
        {
            return Problem(
                detail: "В токене нет claim organizationId.",
                statusCode: StatusCodes.Status403Forbidden,
                title: "Пользователь не привязан к организации");
        }

        var result = await roster.GetAssignmentOptionsAsync(organizationId, cancellationToken);

        return Ok(result);
    }
}
