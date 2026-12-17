using DispatchService.Domain.WorkOrders;

namespace DispatchService.Application.WorkOrders;

/// <summary>Строит компактные ответы команд без полной карточки наряда.</summary>
public static class WorkOrderCommandResultMapper
{
    /// <summary>Результат перехода состояния наряда.</summary>
    /// <param name="workOrder">Наряд.</param>
    public static WorkOrderStateResult MapState(WorkOrder workOrder)
        => new(
            workOrder.Id,
            workOrder.Status.ToString(),
            workOrder.ManualReviewReason,
            workOrder.RejectionReason,
            workOrder.UpdatedAt);

    /// <summary>Результат назначения исполнителей.</summary>
    /// <param name="workOrder">Наряд с активным или завершённым назначением.</param>
    public static WorkOrderAssignmentResult MapAssignment(WorkOrder workOrder)
    {
        var assignment = workOrder.CurrentAssignment
            ?? throw new InvalidOperationException(
                $"У наряда {workOrder.Id} нет назначения для ответа команды.");

        return new WorkOrderAssignmentResult(
            workOrder.Id,
            workOrder.Status.ToString(),
            workOrder.AssignmentVersion,
            new WorkOrderAssignmentView(
                assignment.Id,
                assignment.Status.ToString(),
                assignment.TargetKind.ToString(),
                assignment.TeamId,
                assignment.AssignedAt,
                [
                    .. assignment.Workers
                        .OrderBy(worker => worker.WorkerId)
                        .Select(worker => new WorkOrderAssignmentWorkerView(
                            worker.WorkerId,
                            worker.Role.ToString())),
                ]),
            workOrder.UpdatedAt);
    }

    /// <summary>Результат отправки или проверки отчёта.</summary>
    /// <param name="workOrder">Наряд.</param>
    /// <param name="completion">Проверяемый или отправленный отчёт.</param>
    public static WorkOrderCompletionResult MapCompletion(
        WorkOrder workOrder,
        WorkCompletion completion)
        => new(
            workOrder.Id,
            workOrder.Status.ToString(),
            completion.Id,
            completion.Status.ToString(),
            completion.SubmittedAt,
            completion.ReviewedBy,
            completion.RejectionComment,
            completion.ReviewedAt,
            workOrder.CloseReason?.ToString(),
            workOrder.ClosedAt,
            workOrder.UpdatedAt);

    /// <summary>Результат по последнему отчёту наряда.</summary>
    /// <param name="workOrder">Наряд.</param>
    public static WorkOrderCompletionResult MapLatestCompletion(WorkOrder workOrder)
    {
        var completion = workOrder.LatestCompletion
            ?? throw new InvalidOperationException(
                $"У наряда {workOrder.Id} нет отчёта для ответа команды.");

        return MapCompletion(workOrder, completion);
    }
}
