using System.Text.Json.Serialization;

namespace ContractorSystem.Web.Services;

/// <summary>Страница очереди ручных разборов мэрии.</summary>
public sealed record PagedManualReviews(
    [property: JsonPropertyName("items")] IReadOnlyList<ManualReviewListItemDto> Items,
    [property: JsonPropertyName("page")] int Page,
    [property: JsonPropertyName("pageSize")] int PageSize,
    [property: JsonPropertyName("totalCount")] int TotalCount,
    [property: JsonPropertyName("totalPages")] int TotalPages);

/// <summary>Элемент очереди ручных разборов.</summary>
public sealed record ManualReviewListItemDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("workOrderId")] Guid WorkOrderId,
    [property: JsonPropertyName("incidentId")] Guid IncidentId,
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("reason")] string Reason,
    [property: JsonPropertyName("categoryCode")] string CategoryCode,
    [property: JsonPropertyName("addressText")] string? AddressText,
    [property: JsonPropertyName("contractorId")] Guid ContractorId,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("decision")] string? Decision,
    [property: JsonPropertyName("decidedAt")] DateTimeOffset? DecidedAt);

/// <summary>Карточка ручного разбора для мэрии.</summary>
public sealed record ManualReviewCardDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("workOrderId")] Guid WorkOrderId,
    [property: JsonPropertyName("incidentId")] Guid IncidentId,
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("reason")] string Reason,
    [property: JsonPropertyName("residentComment")] string? ResidentComment,
    [property: JsonPropertyName("categoryCode")] string CategoryCode,
    [property: JsonPropertyName("addressText")] string? AddressText,
    [property: JsonPropertyName("contractorId")] Guid ContractorId,
    [property: JsonPropertyName("incidentIds")] IReadOnlyList<Guid> IncidentIds,
    [property: JsonPropertyName("allowedDecisions")] IReadOnlyList<string> AllowedDecisions,
    [property: JsonPropertyName("decision")] string? Decision,
    [property: JsonPropertyName("decisionReason")] string? DecisionReason,
    [property: JsonPropertyName("newContractorId")] Guid? NewContractorId,
    [property: JsonPropertyName("resultWorkOrderId")] Guid? ResultWorkOrderId,
    [property: JsonPropertyName("decidedBy")] Guid? DecidedBy,
    [property: JsonPropertyName("decidedAt")] DateTimeOffset? DecidedAt,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt);

/// <summary>Данные исходного обращения жителя для карточки ручного разбора.</summary>
public sealed record IncidentDetailsDto(
    [property: JsonPropertyName("incidentId")] Guid IncidentId,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("addressText")] string? AddressText,
    [property: JsonPropertyName("assetKindCode")] string? AssetKindCode,
    [property: JsonPropertyName("latitude")] double Latitude,
    [property: JsonPropertyName("longitude")] double Longitude,
    [property: JsonPropertyName("attachmentIds")] IReadOnlyList<Guid>? AttachmentIds);

/// <summary>Запрос решения мэрии по ручному разбору.</summary>
public sealed record DecideManualReviewRequest(
    [property: JsonPropertyName("decision")] string Decision,
    [property: JsonPropertyName("reason")] string Reason,
    [property: JsonPropertyName("newContractorId")] Guid? NewContractorId);

/// <summary>Результат решения по ручному разбору.</summary>
public sealed record ManualReviewDecisionResultDto(
    [property: JsonPropertyName("manualReviewId")] Guid ManualReviewId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("decision")] string Decision,
    [property: JsonPropertyName("resultWorkOrderId")] Guid? ResultWorkOrderId,
    [property: JsonPropertyName("decidedAt")] DateTimeOffset DecidedAt);
