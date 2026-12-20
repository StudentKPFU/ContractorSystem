using System.Text.Json.Serialization;

namespace ContractorSystem.Web.Services;

/// <summary>Страница очереди нарядов диспетчера.</summary>
public sealed record PagedWorkOrders(
    [property: JsonPropertyName("items")] IReadOnlyList<WorkOrderListItemDto> Items,
    [property: JsonPropertyName("page")] int Page,
    [property: JsonPropertyName("pageSize")] int PageSize,
    [property: JsonPropertyName("totalCount")] int TotalCount,
    [property: JsonPropertyName("totalPages")] int TotalPages);

/// <summary>Элемент очереди нарядов диспетчера.</summary>
public sealed record WorkOrderListItemDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("primaryIncidentId")] Guid PrimaryIncidentId,
    [property: JsonPropertyName("categoryCode")] string CategoryCode,
    [property: JsonPropertyName("addressText")] string? AddressText,
    [property: JsonPropertyName("cityCode")] string? CityCode,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("priority")] string? Priority,
    [property: JsonPropertyName("sla")] WorkOrderSlaListItemDto? Sla,
    [property: JsonPropertyName("assignment")] WorkOrderAssignmentListItemDto? Assignment,
    [property: JsonPropertyName("latestCompletionStatus")] string? LatestCompletionStatus,
    [property: JsonPropertyName("contractorId")] Guid ContractorId,
    [property: JsonPropertyName("contractorName")] string? ContractorName,
    [property: JsonPropertyName("manualReviewReason")] string? ManualReviewReason,
    [property: JsonPropertyName("closeReason")] string? CloseReason,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset UpdatedAt,
    [property: JsonPropertyName("assignedAt")] DateTimeOffset AssignedAt,
    [property: JsonPropertyName("closedAt")] DateTimeOffset? ClosedAt,
    [property: JsonPropertyName("isResidentComplaint")] bool IsResidentComplaint);

/// <summary>Сводка SLA в очереди нарядов.</summary>
public sealed record WorkOrderSlaListItemDto(
    [property: JsonPropertyName("priority")] string? Priority,
    [property: JsonPropertyName("reactionDeadline")] DateTimeOffset ReactionDeadline,
    [property: JsonPropertyName("resolutionDeadline")] DateTimeOffset ResolutionDeadline,
    [property: JsonPropertyName("stoppedAt")] DateTimeOffset? StoppedAt,
    [property: JsonPropertyName("stopReason")] string? StopReason,
    [property: JsonPropertyName("isOverdue")] bool IsOverdue);

/// <summary>Сводка назначения в очереди нарядов.</summary>
public sealed record WorkOrderAssignmentListItemDto(
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("workerCount")] int WorkerCount,
    [property: JsonPropertyName("leadWorkerId")] Guid? LeadWorkerId,
    [property: JsonPropertyName("teamId")] Guid? TeamId,
    [property: JsonPropertyName("assignedAt")] DateTimeOffset AssignedAt,
    [property: JsonPropertyName("teamName")] string? TeamName,
    [property: JsonPropertyName("workerNames")] IReadOnlyList<string>? WorkerNames);

/// <summary>Счётчики вкладок очереди нарядов.</summary>
public sealed record WorkOrderSummaryDto(
    [property: JsonPropertyName("active")] int Active,
    [property: JsonPropertyName("acceptance")] int Acceptance,
    [property: JsonPropertyName("history")] int History,
    [property: JsonPropertyName("all")] int All);

/// <summary>Карточка наряда для диспетчера.</summary>
public sealed record WorkOrderCardDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("primaryIncidentId")] Guid PrimaryIncidentId,
    [property: JsonPropertyName("categoryCode")] string CategoryCode,
    [property: JsonPropertyName("cityCode")] string? CityCode,
    [property: JsonPropertyName("assetId")] Guid? AssetId,
    [property: JsonPropertyName("latitude")] double Latitude,
    [property: JsonPropertyName("longitude")] double Longitude,
    [property: JsonPropertyName("contractorId")] Guid ContractorId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("projectionVersion")] long ProjectionVersion,
    [property: JsonPropertyName("assignmentVersion")] int AssignmentVersion,
    [property: JsonPropertyName("assignedAt")] DateTimeOffset AssignedAt,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset UpdatedAt,
    [property: JsonPropertyName("acceptedAt")] DateTimeOffset? AcceptedAt,
    [property: JsonPropertyName("acceptedBy")] Guid? AcceptedBy,
    [property: JsonPropertyName("rejectedAt")] DateTimeOffset? RejectedAt,
    [property: JsonPropertyName("rejectedBy")] Guid? RejectedBy,
    [property: JsonPropertyName("rejectionReason")] string? RejectionReason,
    [property: JsonPropertyName("manualReviewReason")] string? ManualReviewReason,
    [property: JsonPropertyName("resolvedAt")] DateTimeOffset? ResolvedAt,
    [property: JsonPropertyName("closedAt")] DateTimeOffset? ClosedAt,
    [property: JsonPropertyName("closeReason")] string? CloseReason,
    [property: JsonPropertyName("slaInterval")] SlaIntervalDto? SlaInterval,
    [property: JsonPropertyName("assignment")] WorkOrderAssignmentDto? Assignment,
    [property: JsonPropertyName("completion")] WorkOrderCompletionDto? Completion,
    [property: JsonPropertyName("addressText")] string? AddressText,
    [property: JsonPropertyName("contractorName")] string? ContractorName,
    [property: JsonPropertyName("complaint")] ResidentComplaintDto? Complaint,
    [property: JsonPropertyName("assignments")] IReadOnlyList<WorkOrderAssignmentDto>? Assignments,
    [property: JsonPropertyName("completions")] IReadOnlyList<WorkOrderCompletionDto>? Completions,
    [property: JsonPropertyName("slaIntervals")] IReadOnlyList<SlaIntervalDto>? SlaIntervals,
    [property: JsonPropertyName("routedFacilityId")] Guid? RoutedFacilityId = null);

/// <summary>Интервал SLA в карточке наряда.</summary>
public sealed record SlaIntervalDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("intervalIndex")] int IntervalIndex,
    [property: JsonPropertyName("slaRuleId")] Guid SlaRuleId,
    [property: JsonPropertyName("priority")] string Priority,
    [property: JsonPropertyName("startedAt")] DateTimeOffset StartedAt,
    [property: JsonPropertyName("reactionDeadline")] DateTimeOffset ReactionDeadline,
    [property: JsonPropertyName("resolutionDeadline")] DateTimeOffset ResolutionDeadline,
    [property: JsonPropertyName("stoppedAt")] DateTimeOffset? StoppedAt,
    [property: JsonPropertyName("stopReason")] string? StopReason);

/// <summary>Назначение исполнителей в карточке наряда.</summary>
public sealed record WorkOrderAssignmentDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("targetKind")] string TargetKind,
    [property: JsonPropertyName("teamId")] Guid? TeamId,
    [property: JsonPropertyName("assignedAt")] DateTimeOffset AssignedAt,
    [property: JsonPropertyName("workers")] IReadOnlyList<WorkOrderAssignmentWorkerDto> Workers,
    [property: JsonPropertyName("teamName")] string? TeamName,
    [property: JsonPropertyName("closedAt")] DateTimeOffset? ClosedAt);

/// <summary>Исполнитель в назначении.</summary>
public sealed record WorkOrderAssignmentWorkerDto(
    [property: JsonPropertyName("workerId")] Guid WorkerId,
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("displayName")] string? DisplayName);

/// <summary>Отчёт о выполнении работ в карточке наряда.</summary>
public sealed record WorkOrderCompletionDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("submittedBy")] Guid SubmittedBy,
    [property: JsonPropertyName("leadWorkerId")] Guid? LeadWorkerId,
    [property: JsonPropertyName("attachmentIds")] IReadOnlyList<Guid> AttachmentIds,
    [property: JsonPropertyName("note")] string? Note,
    [property: JsonPropertyName("submittedAt")] DateTimeOffset SubmittedAt,
    [property: JsonPropertyName("reviewedBy")] Guid? ReviewedBy,
    [property: JsonPropertyName("rejectionComment")] string? RejectionComment,
    [property: JsonPropertyName("reviewedAt")] DateTimeOffset? ReviewedAt,
    [property: JsonPropertyName("submittedByName")] string? SubmittedByName,
    [property: JsonPropertyName("leadWorkerName")] string? LeadWorkerName,
    [property: JsonPropertyName("reviewedByName")] string? ReviewedByName);

/// <summary>Страница списка собственных задач исполнителя.</summary>
public sealed record PagedMyWorkOrders(
    [property: JsonPropertyName("items")] IReadOnlyList<MyWorkOrderListItemDto> Items,
    [property: JsonPropertyName("page")] int Page,
    [property: JsonPropertyName("pageSize")] int PageSize,
    [property: JsonPropertyName("totalCount")] int TotalCount,
    [property: JsonPropertyName("totalPages")] int TotalPages);

/// <summary>Элемент списка собственных задач исполнителя.</summary>
public sealed record MyWorkOrderListItemDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("primaryIncidentId")] Guid PrimaryIncidentId,
    [property: JsonPropertyName("categoryCode")] string CategoryCode,
    [property: JsonPropertyName("addressText")] string? AddressText,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("priority")] string? Priority,
    [property: JsonPropertyName("sla")] WorkOrderSlaListItemDto? Sla,
    [property: JsonPropertyName("myRole")] string? MyRole,
    [property: JsonPropertyName("teamId")] Guid? TeamId,
    [property: JsonPropertyName("assignedAt")] DateTimeOffset AssignedAt,
    [property: JsonPropertyName("latestCompletionStatus")] string? LatestCompletionStatus,
    [property: JsonPropertyName("closeReason")] string? CloseReason,
    [property: JsonPropertyName("closedAt")] DateTimeOffset? ClosedAt);

/// <summary>Претензия жителя, по которой создан наряд.</summary>
public sealed record ResidentComplaintDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("sourceWorkOrderId")] Guid SourceWorkOrderId,
    [property: JsonPropertyName("comment")] string? Comment,
    [property: JsonPropertyName("decidedAt")] DateTimeOffset DecidedAt);

/// <summary>Варианты назначения: доступные исполнители и бригады.</summary>
public sealed record AssignmentOptionsDto(
    [property: JsonPropertyName("workers")] IReadOnlyList<AssignmentWorkerOptionDto> Workers,
    [property: JsonPropertyName("teams")] IReadOnlyList<AssignmentTeamOptionDto> Teams);

/// <summary>Исполнитель, доступный для назначения.</summary>
public sealed record AssignmentWorkerOptionDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("displayName")] string DisplayName,
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("canBeLead")] bool CanBeLead);

/// <summary>Бригада, доступная для назначения.</summary>
public sealed record AssignmentTeamOptionDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("foremanWorkerId")] Guid? ForemanWorkerId,
    [property: JsonPropertyName("foremanDisplayName")] string? ForemanDisplayName,
    [property: JsonPropertyName("members")] IReadOnlyList<AssignmentTeamMemberOptionDto> Members);

/// <summary>Участник бригады, доступный для назначения.</summary>
public sealed record AssignmentTeamMemberOptionDto(
    [property: JsonPropertyName("workerId")] Guid WorkerId,
    [property: JsonPropertyName("displayName")] string DisplayName,
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("canBeLead")] bool CanBeLead);
