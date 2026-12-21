using System.Text.Json.Serialization;

namespace ContractorSystem.Web.Services;

/// <summary>Страница списка обращений жителя.</summary>
public sealed record PagedReports(
    [property: JsonPropertyName("items")] IReadOnlyList<ReportListItem> Items,
    [property: JsonPropertyName("page")] int Page,
    [property: JsonPropertyName("pageSize")] int PageSize,
    [property: JsonPropertyName("totalCount")] int TotalCount,
    [property: JsonPropertyName("totalPages")] int TotalPages);

/// <summary>Элемент списка обращений жителя.</summary>
public sealed record ReportListItem(
    [property: JsonPropertyName("reportId")] Guid ReportId,
    [property: JsonPropertyName("incidentId")] Guid IncidentId,
    [property: JsonPropertyName("categoryCode")] string CategoryCode,
    [property: JsonPropertyName("addressText")] string? AddressText,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("incidentStatus")] string IncidentStatus,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset UpdatedAt);

/// <summary>Карточка обращения жителя.</summary>
public sealed record ReportCard(
    [property: JsonPropertyName("reportId")] Guid ReportId,
    [property: JsonPropertyName("incidentId")] Guid IncidentId,
    [property: JsonPropertyName("categoryCode")] string CategoryCode,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("addressText")] string? AddressText,
    [property: JsonPropertyName("assetKindCode")] string? AssetKindCode,
    [property: JsonPropertyName("latitude")] double Latitude,
    [property: JsonPropertyName("longitude")] double Longitude,
    [property: JsonPropertyName("attachmentIds")] IReadOnlyList<Guid> AttachmentIds,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("validatedAt")] DateTimeOffset? ValidatedAt,
    [property: JsonPropertyName("incident")] IncidentSummary Incident);

/// <summary>Связанный с обращением инцидент (нужные для карточки поля).</summary>
public sealed record IncidentSummary(
    [property: JsonPropertyName("incidentId")] Guid IncidentId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("closeReason")] string? CloseReason,
    [property: JsonPropertyName("closeComment")] string? CloseComment,
    [property: JsonPropertyName("registeredAt")] DateTimeOffset RegisteredAt,
    [property: JsonPropertyName("resolvedAt")] DateTimeOffset? ResolvedAt,
    [property: JsonPropertyName("closedAt")] DateTimeOffset? ClosedAt,
    [property: JsonPropertyName("currentWindow")] ComplaintWindowDto? CurrentWindow = null,
    [property: JsonPropertyName("decisions")] IReadOnlyList<ResidentDecisionDto>? Decisions = null);

/// <summary>Окно подтверждения жителем в API.</summary>
public sealed record ComplaintWindowDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("sourceWorkOrderId")] Guid SourceWorkOrderId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("openedAt")] DateTimeOffset OpenedAt,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset ExpiresAt,
    [property: JsonPropertyName("closedAt")] DateTimeOffset? ClosedAt);

/// <summary>Решение жителя по окну подтверждения.</summary>
public sealed record ResidentDecisionDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("decision")] string Decision,
    [property: JsonPropertyName("comment")] string? Comment,
    [property: JsonPropertyName("decidedAt")] DateTimeOffset DecidedAt);

/// <summary>Запрос претензии жителя к результату работ.</summary>
public sealed record RejectIncidentRequest(
    [property: JsonPropertyName("comment")] string Comment);

/// <summary>Ответ на решение жителя по инциденту.</summary>
public sealed record ResidentDecisionResultDto(
    [property: JsonPropertyName("incidentId")] Guid IncidentId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("closeReason")] string? CloseReason,
    [property: JsonPropertyName("closedAt")] DateTimeOffset? ClosedAt,
    [property: JsonPropertyName("currentWindow")] ComplaintWindowDto? CurrentWindow);

/// <summary>Запрос на регистрацию обращения.</summary>
public sealed record CreateReportRequest(
    [property: JsonPropertyName("categoryCode")] string CategoryCode,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("addressText")] string? AddressText,
    [property: JsonPropertyName("latitude")] double Latitude,
    [property: JsonPropertyName("longitude")] double Longitude,
    [property: JsonPropertyName("assetKindCode")] string? AssetKindCode,
    [property: JsonPropertyName("attachmentIds")] IReadOnlyList<Guid> AttachmentIds);

/// <summary>Ответ на регистрацию обращения.</summary>
public sealed record CreateReportResponse(
    [property: JsonPropertyName("reportId")] Guid ReportId,
    [property: JsonPropertyName("incidentId")] Guid IncidentId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("registeredAt")] DateTimeOffset RegisteredAt);

/// <summary>Запрос необязательной AI-подсказки категории обращения.</summary>
public sealed record SuggestReportCategoryRequest(
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("assetKindCode")] string? AssetKindCode);

/// <summary>Ответ с одной подсказкой категории либо без неё.</summary>
public sealed record CategorySuggestionResponse(
    [property: JsonPropertyName("suggestion")] CategorySuggestionDto? Suggestion);

/// <summary>Подсказка активной категории обращения.</summary>
public sealed record CategorySuggestionDto(
    [property: JsonPropertyName("categoryCode")] string CategoryCode,
    [property: JsonPropertyName("categoryName")] string CategoryName,
    [property: JsonPropertyName("reason")] string Reason);
