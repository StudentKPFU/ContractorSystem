using Contracts.Events;
using IncidentService.Api.Contracts;
using IncidentService.Api.Security;
using IncidentService.Application.Abstractions;
using IncidentService.Application.Incidents;
using IncidentService.Application.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace IncidentService.Api.Controllers;

/// <summary>
/// Обращения жителей.
/// </summary>
/// <param name="handler">Регистрация обращения и инцидента.</param>
/// <param name="currentUser">Текущий пользователь запроса.</param>
/// <remarks>
/// Только для аутентифицированных: токен выдаёт Keycloak, шлюз передаёт его в
/// <c>Authorization</c>, житель определяется claim'ом <c>sub</c>.
/// </remarks>
[ApiController]
[Authorize]
[Route("api/v1/reports")]
public sealed class ReportsController(
    IRegisterReportHandler handler,
    IReportCategorySuggestionHandler categorySuggestionHandler,
    IIncidentReadQuery readQuery,
    ICurrentUser currentUser) : ControllerBase
{
    private const string IdempotencyKeyHeader = "Idempotency-Key";
    private const string ResidentRole = "Resident";
    private const string CityAdminRole = "CityAdmin";
    private const int MaxAttachments = 20;

    /// <summary>
    /// Регистрирует обращение и инцидент. Повтор с тем же <c>Idempotency-Key</c> возвращает
    /// тот же результат и не создаёт нового инцидента.
    /// </summary>
    /// <param name="request">Данные обращения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost]
    [ProducesResponseType(typeof(RegisterReportResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(RegisterReportResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Register(
        [FromBody] RegisterReportRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Токен проверен, но в нём может не быть пригодного идентификатора (например, sub не UUID).
        if (currentUser.UserId is not { } residentId)
        {
            return ProblemResult(
                StatusCodes.Status401Unauthorized,
                "Пользователь не определён",
                "В токене нет идентификатора пользователя: ожидается claim sub (житель) или employeeId (сотрудник).");
        }

        if (!currentUser.Roles.Contains(ResidentRole, StringComparer.Ordinal))
        {
            return ProblemResult(
                StatusCodes.Status403Forbidden,
                "Недостаточно прав",
                "Создавать обращения может только житель (роль Resident).");
        }

        if (!TryReadIdempotencyKey(out var idempotencyKey, out var keyError))
        {
            return ProblemResult(StatusCodes.Status400BadRequest, "Некорректный Idempotency-Key", keyError);
        }

        if (request.AttachmentIds.Count > MaxAttachments)
        {
            return ProblemResult(
                StatusCodes.Status400BadRequest,
                "Слишком много вложений",
                $"Допустимо не больше {MaxAttachments} вложений.");
        }

        var command = new RegisterReportCommand(
            ResidentId: residentId,
            IdempotencyKey: idempotencyKey,
            CorrelationId: CorrelationContext.Current ?? Guid.CreateVersion7(),
            CategoryCode: request.CategoryCode.Trim(),
            Description: request.Description.Trim(),
            AddressText: string.IsNullOrWhiteSpace(request.AddressText) ? null : request.AddressText.Trim(),
            Latitude: request.Latitude,
            Longitude: request.Longitude,
            AttachmentIds: request.AttachmentIds,
            AssetKindCode: string.IsNullOrWhiteSpace(request.AssetKindCode) ? null : request.AssetKindCode.Trim());

        RegisterReportResult result;

        try
        {
            result = await handler.HandleAsync(command, cancellationToken);
        }
        catch (InvalidCategoryException exception)
        {
            return ProblemResult(StatusCodes.Status400BadRequest, "Неизвестная категория", exception.Message);
        }

        var body = new RegisterReportResponse(
            result.ReportId,
            result.IncidentId,
            "Registered",
            result.RegisteredAt);

        return result.Created
            ? Created($"/api/v1/reports/{result.ReportId}", body)
            : Ok(body);
    }

    /// <summary>
    /// Подбирает одну категорию обращения по описанию через необязательную AI-подсказку.
    /// </summary>
    /// <param name="request">Описание проблемы и необязательный вид объекта.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpPost("category-suggestions")]
    [Authorize(Roles = ResidentRole)]
    [EnableRateLimiting(CategorySuggestionRateLimitPolicy.Name)]
    [ProducesResponseType(typeof(ReportCategorySuggestionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SuggestCategory(
        [FromBody] SuggestReportCategoryRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (currentUser.UserId is null)
        {
            return ProblemResult(
                StatusCodes.Status401Unauthorized,
                "Пользователь не определён",
                "В токене нет идентификатора пользователя.");
        }

        var description = request.Description.Trim();

        if (description.Length is < ReportCategorySuggestionRules.MinDescriptionLength
            or > ReportCategorySuggestionRules.MaxDescriptionLength)
        {
            return ProblemResult(
                StatusCodes.Status400BadRequest,
                "Некорректное описание",
                "Описание должно содержать от 10 до 4000 символов.");
        }

        var assetKindCode = string.IsNullOrWhiteSpace(request.AssetKindCode)
            ? null
            : request.AssetKindCode.Trim();

        if (assetKindCode is { Length: > ReportCategorySuggestionRules.MaxAssetKindCodeLength })
        {
            return ProblemResult(
                StatusCodes.Status400BadRequest,
                "Некорректный вид объекта",
                "Код вида объекта не должен быть длиннее 64 символов.");
        }

        try
        {
            var suggestion = await categorySuggestionHandler.HandleAsync(
                new SuggestReportCategoryQuery(description, assetKindCode),
                cancellationToken);

            var response = new ReportCategorySuggestionResponse(
                suggestion is null
                    ? null
                    : new ReportCategorySuggestionDto(
                        suggestion.CategoryCode,
                        suggestion.CategoryName,
                        suggestion.Reason));

            return Ok(response);
        }
        catch (ReportCategorySuggestionUnavailableException)
        {
            return ProblemResult(
                StatusCodes.Status503ServiceUnavailable,
                "Подсказка категории временно недоступна",
                "Выберите категорию вручную или попробуйте позже.");
        }
    }

    /// <summary>Список обращений текущего жителя.</summary>
    /// <param name="request">Фильтры и пагинация.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet]
    [Authorize(Roles = ResidentRole)]
    public async Task<IActionResult> GetMine(
        [FromQuery] ReportListRequest request,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } residentId)
        {
            return ProblemResult(
                StatusCodes.Status401Unauthorized,
                "Пользователь не определён",
                "В токене нет идентификатора пользователя.");
        }

        try
        {
            var result = await readQuery.GetResidentReportsAsync(
                residentId,
                new ReportListFilter(request.IncidentStatus, request.Page, request.PageSize),
                cancellationToken);
            return Ok(result);
        }
        catch (IncidentQueryValidationException exception)
        {
            return ProblemResult(
                StatusCodes.Status400BadRequest,
                "Некорректная пагинация",
                exception.Message);
        }
    }

    /// <summary>Карточка обращения для жителя-владельца или CityAdmin.</summary>
    /// <param name="reportId">Идентификатор обращения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    [HttpGet("{reportId:guid}")]
    [Authorize(Roles = $"{ResidentRole},{CityAdminRole}")]
    public async Task<IActionResult> GetById(
        Guid reportId,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return ProblemResult(
                StatusCodes.Status401Unauthorized,
                "Пользователь не определён",
                "В токене нет идентификатора пользователя.");
        }

        var isCityAdmin = currentUser.Roles.Contains(CityAdminRole, StringComparer.Ordinal);
        var report = await readQuery.GetReportAsync(
            reportId,
            isCityAdmin ? null : userId,
            isCityAdmin,
            cancellationToken);

        return report is null
            ? ProblemResult(StatusCodes.Status404NotFound, "Обращение не найдено", "Обращение не найдено.")
            : Ok(report);
    }

    private bool TryReadIdempotencyKey(out Guid idempotencyKey, out string error)
    {
        idempotencyKey = Guid.Empty;
        error = string.Empty;

        var header = Request.Headers[IdempotencyKeyHeader].ToString();

        if (string.IsNullOrWhiteSpace(header))
        {
            error = $"Обязательный заголовок {IdempotencyKeyHeader} отсутствует.";
            return false;
        }

        if (!Guid.TryParse(header, out idempotencyKey))
        {
            error = $"Заголовок {IdempotencyKeyHeader} должен содержать UUID.";
            return false;
        }

        return true;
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
