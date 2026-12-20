using DispatchService.Domain.WorkOrders;

namespace DispatchService.Application.WorkOrders;

/// <summary>
/// Преобразует доменный наряд в карточку для API.
/// </summary>
public static class WorkOrderViewMapper
{
    /// <summary>Строит карточку наряда.</summary>
    /// <param name="workOrder">Наряд с загруженными интервалами SLA, назначениями и отчётами.</param>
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
                : MapInterval(interval),
            Assignment: workOrder.CurrentAssignment is { } assignment
                ? MapAssignment(assignment)
                : null,
            Completion: workOrder.LatestCompletion is { } completion
                ? MapCompletion(completion)
                : null,
            AddressText: workOrder.AddressText,
            Assignments:
            [
                .. workOrder.Assignments
                    .OrderByDescending(assignment => assignment.AssignedAt)
                    .ThenByDescending(assignment => assignment.Id)
                    .Select(MapAssignment),
            ],
            Completions:
            [
                .. workOrder.Completions
                    .OrderByDescending(completion => completion.SubmittedAt)
                    .ThenByDescending(completion => completion.Id)
                    .Select(MapCompletion),
            ],
            SlaIntervals:
            [
                .. workOrder.SlaIntervals
                    .OrderBy(item => item.IntervalIndex)
                    .Select(MapInterval),
            ],
            RoutedFacilityId: workOrder.RoutedFacilityId);
    }

    private static WorkOrderAssignmentView MapAssignment(WorkOrderAssignment assignment)
        => new(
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
            ],
            ClosedAt: assignment.ClosedAt);

    private static WorkOrderCompletionView MapCompletion(WorkCompletion completion)
        => new(
            completion.Id,
            completion.Status.ToString(),
            completion.SubmittedBy,
            completion.LeadWorkerId,
            completion.AttachmentIds,
            completion.Note,
            completion.SubmittedAt,
            completion.ReviewedBy,
            completion.RejectionComment,
            completion.ReviewedAt);

    private static SlaIntervalView MapInterval(SlaInterval interval)
        => new(
            interval.Id,
            interval.IntervalIndex,
            interval.SlaRuleId,
            interval.Priority,
            interval.StartedAt,
            interval.ReactionDeadline,
            interval.ResolutionDeadline,
            interval.StoppedAt,
            interval.StopReason?.ToString());
}
