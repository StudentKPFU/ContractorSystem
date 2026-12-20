using System.Text.Json.Serialization;

namespace ContractorSystem.Web.Services;

/// <summary>Тело запроса отправки отчёта о выполнении работ.</summary>
public sealed record SubmitWorkCompletionRequest(
    [property: JsonPropertyName("attachmentIds")] IReadOnlyList<Guid> AttachmentIds,
    [property: JsonPropertyName("note")] string? Note);

/// <summary>Запрос на отклонение наряда организацией.</summary>
public sealed record RejectWorkOrderRequest(
    [property: JsonPropertyName("reason")] string Reason);

/// <summary>Запрос назначения наряда одному исполнителю.</summary>
public sealed record AssignWorkOrderToWorkerRequest(
    [property: JsonPropertyName("workerId")] Guid WorkerId);

/// <summary>Запрос назначения части бригады с главным.</summary>
public sealed record AssignWorkOrderToTeamMembersRequest(
    [property: JsonPropertyName("teamId")] Guid TeamId,
    [property: JsonPropertyName("workerIds")] IReadOnlyList<Guid> WorkerIds,
    [property: JsonPropertyName("leadWorkerId")] Guid LeadWorkerId);

/// <summary>Запрос назначения всей бригады.</summary>
public sealed record AssignWorkOrderToWholeCrewRequest(
    [property: JsonPropertyName("teamId")] Guid TeamId);

/// <summary>Запрос отклонения отчёта о выполнении.</summary>
public sealed record RejectWorkCompletionRequest(
    [property: JsonPropertyName("comment")] string Comment);

/// <summary>Результат команды состояния наряда.</summary>
public sealed record WorkOrderStateResultDto(
    [property: JsonPropertyName("workOrderId")] Guid WorkOrderId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("manualReviewReason")] string? ManualReviewReason,
    [property: JsonPropertyName("rejectionReason")] string? RejectionReason,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset UpdatedAt);

/// <summary>Результат команды назначения или переназначения.</summary>
public sealed record WorkOrderAssignmentResultDto(
    [property: JsonPropertyName("workOrderId")] Guid WorkOrderId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("assignmentVersion")] int AssignmentVersion,
    [property: JsonPropertyName("assignment")] WorkOrderAssignmentDto Assignment,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset UpdatedAt);

/// <summary>Результат команды проверки отчёта.</summary>
public sealed record WorkOrderCompletionResultDto(
    [property: JsonPropertyName("workOrderId")] Guid WorkOrderId,
    [property: JsonPropertyName("workOrderStatus")] string WorkOrderStatus,
    [property: JsonPropertyName("completionId")] Guid CompletionId,
    [property: JsonPropertyName("completionStatus")] string CompletionStatus,
    [property: JsonPropertyName("submittedAt")] DateTimeOffset SubmittedAt,
    [property: JsonPropertyName("reviewedBy")] Guid? ReviewedBy,
    [property: JsonPropertyName("rejectionComment")] string? RejectionComment,
    [property: JsonPropertyName("reviewedAt")] DateTimeOffset? ReviewedAt,
    [property: JsonPropertyName("closeReason")] string? CloseReason,
    [property: JsonPropertyName("closedAt")] DateTimeOffset? ClosedAt,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset UpdatedAt);
