using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NSIService.Application.Catalog;

namespace NSIService.Api.Controllers;

/// <summary>
/// Справочники NSI: публикация версий и выдача снимков потребителям.
/// </summary>
/// <remarks>
/// Публиковать версии может только администрация города, забирать снимки — любой
/// аутентифицированный сервис или сотрудник: данные справочников не содержат персональной
/// информации, но выдаются только внутри периметра.
/// </remarks>
/// <param name="snapshotService">Выдача снимка опубликованной версии.</param>
/// <param name="publisher">Публикация новой версии.</param>
[ApiController]
[Authorize]
[Route("api/v1/catalog")]
public sealed class CatalogController(
    ICatalogSnapshotService snapshotService,
    ICatalogVersionPublisher publisher) : ControllerBase
{
    private const string CityAdminRole = "CityAdmin";

    /// <summary>
    /// Снимок справочника. Без параметра отдаётся последняя опубликованная версия.
    /// </summary>
    /// <param name="scope">Имя справочника: Cities, Organizations, Categories, Facilities, Employees, Teams, SLARules.</param>
    /// <param name="version">Запрошенная версия; должна совпадать с последней опубликованной.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet("{scope}/snapshot")]
    [ProducesResponseType(typeof(CatalogSnapshot), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> GetSnapshot(
        string scope,
        [FromQuery] long? version,
        CancellationToken cancellationToken)
    {
        try
        {
            var snapshot = await snapshotService.GetAsync(scope, version, cancellationToken);
            return Ok(snapshot);
        }
        catch (CatalogScopeNotSupportedException exception)
        {
            return Problem(
                title: "Справочник не поддерживается",
                detail: exception.Message,
                statusCode: StatusCodes.Status400BadRequest);
        }
        catch (CatalogNotPublishedException exception)
        {
            return Problem(
                title: "Справочник ещё не публиковался",
                detail: exception.Message,
                statusCode: StatusCodes.Status404NotFound);
        }
        catch (CatalogVersionConflictException exception)
        {
            return Problem(
                title: "Версия недоступна",
                detail: exception.Message,
                statusCode: StatusCodes.Status409Conflict);
        }
    }

    /// <summary>
    /// Публикует новую версию справочника и ставит событие <c>CatalogVersionPublished</c> в Outbox.
    /// </summary>
    /// <param name="scope">Имя справочника.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("{scope}/publish")]
    [Authorize(Roles = CityAdminRole)]
    [ProducesResponseType(typeof(CatalogVersionPublishedResult), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Publish(string scope, CancellationToken cancellationToken)
    {
        var actorId = ResolveActorId();

        if (actorId is null)
        {
            return Problem(
                title: "Пользователь не определён",
                detail: "В токене нет идентификатора пользователя: ожидается claim sub или employeeId.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var actor = new CatalogActor(
            actorId.Value,
            User.Identity?.Name,
            User.FindFirst("roles")?.Value);

        try
        {
            var result = await publisher.PublishAsync(scope, actor, cancellationToken);
            return Created($"/api/v1/catalog/{scope}/snapshot?version={result.CatalogVersion}", result);
        }
        catch (CatalogScopeNotSupportedException exception)
        {
            return Problem(
                title: "Справочник не поддерживается",
                detail: exception.Message,
                statusCode: StatusCodes.Status400BadRequest);
        }
        catch (CatalogVersionConflictException exception)
        {
            return Problem(
                title: "Конфликт версий",
                detail: exception.Message,
                statusCode: StatusCodes.Status409Conflict);
        }
    }

    private Guid? ResolveActorId()
    {
        var value = User.FindFirst("employeeId")?.Value ?? User.FindFirst("sub")?.Value;

        return Guid.TryParse(value, out var parsed) ? parsed : null;
    }
}
