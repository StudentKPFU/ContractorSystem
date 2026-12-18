using DispatchService.Domain.WorkOrders;

namespace DispatchService.Application.WorkOrders;

/// <summary>Результат команды, меняющей состояние наряда.</summary>
/// <param name="WorkOrderId">Идентификатор наряда.</param>
/// <param name="Status">Новый статус наряда.</param>
/// <param name="ManualReviewReason">Причина ручного разбора, если применимо.</param>
/// <param name="RejectionReason">Причина отказа организации, если применимо.</param>
/// <param name="UpdatedAt">Момент обновления.</param>
public sealed record WorkOrderStateResult(
    Guid WorkOrderId,
    string Status,
    string? ManualReviewReason,
    string? RejectionReason,
    DateTimeOffset UpdatedAt);

/// <summary>Результат команды назначения или переназначения исполнителей.</summary>
/// <param name="WorkOrderId">Идентификатор наряда.</param>
/// <param name="Status">Статус наряда.</param>
/// <param name="AssignmentVersion">Версия назначения.</param>
/// <param name="Assignment">Текущее назначение.</param>
/// <param name="UpdatedAt">Момент обновления.</param>
public sealed record WorkOrderAssignmentResult(
    Guid WorkOrderId,
    string Status,
    int AssignmentVersion,
    WorkOrderAssignmentView Assignment,
    DateTimeOffset UpdatedAt);

/// <summary>Результат команды отправки или проверки отчёта о выполнении.</summary>
/// <param name="WorkOrderId">Идентификатор наряда.</param>
/// <param name="WorkOrderStatus">Статус наряда.</param>
/// <param name="CompletionId">Идентификатор отчёта.</param>
/// <param name="CompletionStatus">Статус отчёта.</param>
/// <param name="SubmittedAt">Момент отправки отчёта.</param>
/// <param name="ReviewedBy">Кто проверил отчёт.</param>
/// <param name="RejectionComment">Комментарий отклонения.</param>
/// <param name="ReviewedAt">Момент проверки.</param>
/// <param name="CloseReason">Причина закрытия наряда, если применимо.</param>
/// <param name="ClosedAt">Момент закрытия наряда.</param>
/// <param name="UpdatedAt">Момент обновления наряда.</param>
public sealed record WorkOrderCompletionResult(
    Guid WorkOrderId,
    string WorkOrderStatus,
    Guid CompletionId,
    string CompletionStatus,
    DateTimeOffset SubmittedAt,
    Guid? ReviewedBy,
    string? RejectionComment,
    DateTimeOffset? ReviewedAt,
    string? CloseReason,
    DateTimeOffset? ClosedAt,
    DateTimeOffset UpdatedAt);
