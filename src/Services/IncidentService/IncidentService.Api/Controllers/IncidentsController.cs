using Contracts.Events;
using IncidentService.Api.Contracts;
using IncidentService.Application.Abstractions;
using IncidentService.Application.Incidents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IncidentService.Api.Controllers;

/// <summary>
/// Чтение инцидентов и решения жителя по окну подтверждения.
/// </summary>
/// <param name="readQuery">Read-модель инцидентов.</param>
/// <param name="decisionHandler">Подтверждение и претензия жителя.</param>
/// <param name="currentUser">Текущий пользователь запроса.</param>
[ApiController]
[Authorize]
[Route("api/v1/incidents")]
public sealed class IncidentsController(
    IIncidentReadQuery readQuery,
    IResidentDecisionHandler decisionHandler,
    ICurrentUser currentUser) : ControllerBase
{
    private const string ResidentRole = "Resident";
    private const string CityAdminRole = "CityAdmin";

    /// <summary>Список инцидентов текущего жителя.</summary>
    /// <param name="request">Фильтры и пагинация.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet("/api/v1/me/incidents")]
    [Authorize(Roles = ResidentRole)]
    public async Task<IActionResult> GetMyIncidents(
        [FromQuery] IncidentListRequest request,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } residentId)
        {
            return ProblemResult(StatusCodes.Status401Unauthorized, "Пользователь не определён");
        }

        try
        {
            var result = await readQuery.GetResidentIncidentsAsync(
                residentId,
                ToFilter(request, includeResident: false),
                cancellationToken);
            return Ok(result);
        }
        catch (IncidentQueryValidationException exception)
        {
            return ProblemResult(StatusCodes.Status400BadRequest, exception.Message);
        }
    }

    /// <summary>Список всех инцидентов для CityAdmin.</summary>
    /// <param name="request">Фильтры и пагинация.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet("/api/v1/city/incidents")]
    [Authorize(Roles = CityAdminRole)]
    public async Task<IActionResult> GetCityIncidents(
        [FromQuery] IncidentListRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await readQuery.GetCityIncidentsAsync(
                ToFilter(request, includeResident: true),
                cancellationToken);
            return Ok(result);
        }
        catch (IncidentQueryValidationException exception)
        {
            return ProblemResult(StatusCodes.Status400BadRequest, exception.Message);
        }
    }

    /// <summary>Карточка инцидента для жителя-владельца или CityAdmin.</summary>
    /// <param name="incidentId">Идентификатор инцидента.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet("{incidentId:guid}")]
    [Authorize(Roles = $"{ResidentRole},{CityAdminRole}")]
    public async Task<IActionResult> GetIncident(
        Guid incidentId,
        CancellationToken cancellationToken)
    {
        if (ResolveReadActor(out var residentId, out var isCityAdmin) is { } problem)
        {
            return problem;
        }

        var result = await readQuery.GetIncidentAsync(
            incidentId,
            residentId,
            isCityAdmin,
            cancellationToken);

        return result is null
            ? ProblemResult(StatusCodes.Status404NotFound, "Инцидент не найден")
            : Ok(result);
    }

    /// <summary>Краткое состояние результата для решения жителя.</summary>
    /// <param name="incidentId">Идентификатор инцидента.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet("{incidentId:guid}/resolution")]
    [Authorize(Roles = $"{ResidentRole},{CityAdminRole}")]
    public async Task<IActionResult> GetResolution(
        Guid incidentId,
        CancellationToken cancellationToken)
    {
        if (ResolveReadActor(out var residentId, out var isCityAdmin) is { } problem)
        {
            return problem;
        }

        var result = await readQuery.GetResolutionAsync(
            incidentId,
            residentId,
            isCityAdmin,
            cancellationToken);

        return result is null
            ? ProblemResult(StatusCodes.Status404NotFound, "Инцидент не найден")
            : Ok(result);
    }

    /// <summary>Подтверждает устранение и закрывает инцидент.</summary>
    /// <param name="incidentId">Идентификатор инцидента.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{incidentId:guid}/confirm")]
    [Authorize(Roles = ResidentRole)]
    public async Task<IActionResult> Confirm(
        Guid incidentId,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } residentId)
        {
            return ProblemResult(StatusCodes.Status401Unauthorized, "Пользователь не определён");
        }

        try
        {
            var result = await decisionHandler.ConfirmAsync(
                incidentId,
                residentId,
                CorrelationContext.Current ?? Guid.CreateVersion7(),
                cancellationToken);
            return Ok(result);
        }
        catch (IncidentNotFoundException)
        {
            return ProblemResult(StatusCodes.Status404NotFound, "Инцидент не найден");
        }
        catch (ResidentDecisionConflictException exception)
        {
            return ProblemResult(StatusCodes.Status409Conflict, exception.Message);
        }
    }

    /// <summary>Фиксирует претензию жителя к результату работ.</summary>
    /// <param name="incidentId">Идентификатор инцидента.</param>
    /// <param name="request">Комментарий к претензии.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{incidentId:guid}/reject")]
    [Authorize(Roles = ResidentRole)]
    public async Task<IActionResult> Reject(
        Guid incidentId,
        [FromBody] RejectIncidentRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (currentUser.UserId is not { } residentId)
        {
            return ProblemResult(StatusCodes.Status401Unauthorized, "Пользователь не определён");
        }

        try
        {
            var result = await decisionHandler.RejectAsync(
                incidentId,
                residentId,
                request.Comment ?? string.Empty,
                CorrelationContext.Current ?? Guid.CreateVersion7(),
                cancellationToken);
            return Ok(result);
        }
        catch (IncidentNotFoundException)
        {
            return ProblemResult(StatusCodes.Status404NotFound, "Инцидент не найден");
        }
        catch (ResidentDecisionConflictException exception)
        {
            return ProblemResult(StatusCodes.Status409Conflict, exception.Message);
        }
        catch (ArgumentException exception)
        {
            return ProblemResult(StatusCodes.Status400BadRequest, exception.Message);
        }
    }

    private static IncidentListFilter ToFilter(IncidentListRequest request, bool includeResident)
        => new(
            request.Status,
            request.WindowStatus,
            request.CategoryCode,
            includeResident ? request.ResidentId : null,
            request.Page,
            request.PageSize);

    private ObjectResult? ResolveReadActor(out Guid? residentId, out bool isCityAdmin)
    {
        residentId = currentUser.UserId;
        isCityAdmin = currentUser.Roles.Contains(CityAdminRole, StringComparer.Ordinal);

        if (currentUser.UserId is null)
        {
            return ProblemResult(StatusCodes.Status401Unauthorized, "Пользователь не определён");
        }

        if (isCityAdmin)
        {
            residentId = null;
        }

        return null;
    }

    private ObjectResult ProblemResult(int statusCode, string detail)
    {
        var result = Problem(
            statusCode: statusCode,
            title: "Запрос не выполнен",
            detail: detail);

        if (result.Value is ProblemDetails problem)
        {
            problem.Extensions["correlationId"] = CorrelationContext.Current;
        }

        return result;
    }
}
