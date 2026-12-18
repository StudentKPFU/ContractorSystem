using DispatchService.Domain.WorkOrders;

namespace DispatchService.Application.WorkOrders;

/// <summary>
/// Преобразует доменный наряд в карточку для API.
/// </summary>
public static class WorkOrderViewMapper
{
    /// <summary>Строит карточку наряда.</summary>
    /// <param name="workOrder">Наряд с загруженными интервалами SLA.</param>
    /// <returns>Карточка наряда.</returns>
    public static WorkOrderView Map(WorkOrder workOrder)
    {
        ArgumentNullException.ThrowIfNull(workOrder);

        var interval = workOrder.ActiveSlaInterval
            ?? workOrder.SlaIntervals
                .OrderByDescending(item => item.IntervalIndex)
                .FirstOrDefault();

        return new WorkOrderView(
            Id: workOrder.Id,
            PrimaryIncidentId: workOrder.PrimaryIncidentId,
            CategoryCode: workOrder.CategoryCode,
            CityCode: workOrder.CityCode,
            AssetId: workOrder.AssetId,
            Latitude: workOrder.Latitude,
            Longitude: workOrder.Longitude,
            ContractorId: workOrder.ContractorId,
            Status: workOrder.Status.ToString(),
            ProjectionVersion: workOrder.ProjectionVersion,
            AssignmentVersion: workOrder.AssignmentVersion,
            AssignedAt: workOrder.AssignedAt,
            CreatedAt: workOrder.CreatedAt,
            UpdatedAt: workOrder.UpdatedAt,
            AcceptedAt: workOrder.AcceptedAt,
            AcceptedBy: workOrder.AcceptedBy,
            RejectedAt: workOrder.RejectedAt,
            RejectedBy: workOrder.RejectedBy,
            RejectionReason: workOrder.RejectionReason,
            ManualReviewReason: workOrder.ManualReviewReason,
            ResolvedAt: workOrder.ResolvedAt,
            ClosedAt: workOrder.ClosedAt,
            CloseReason: workOrder.CloseReason?.ToString(),
            SlaInterval: interval is null
                ? null
                : new SlaIntervalView(
                    interval.Id,
                    interval.IntervalIndex,
                    interval.SlaRuleId,
                    interval.Priority,
                    interval.StartedAt,
                    interval.ReactionDeadline,
                    interval.ResolutionDeadline,
                    interval.StoppedAt,
                    interval.StopReason?.ToString()),
            Assignment: workOrder.CurrentAssignment is { } assignment
                ? new WorkOrderAssignmentView(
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
                    ])
                : null,
            Completion: workOrder.LatestCompletion is { } completion
                ? new WorkOrderCompletionView(
                    completion.Id,
                    completion.Status.ToString(),
                    completion.SubmittedBy,
                    completion.LeadWorkerId,
                    completion.AttachmentIds,
                    completion.Note,
                    completion.SubmittedAt,
                    completion.ReviewedBy,
                    completion.RejectionComment,
                    completion.ReviewedAt)
                : null,
            AddressText: workOrder.AddressText);
    }
}
