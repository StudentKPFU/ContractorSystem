using DispatchService.Application.WorkOrders;
using DispatchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Infrastructure.WorkOrders;

/// <summary>
/// Читает карточку наряда с проверкой принадлежности организации.
/// </summary>
/// <param name="dbContext">Контекст базы Dispatch.</param>
public sealed class GetWorkOrderHandler(DispatchDbContext dbContext) : IWorkOrderQuery
{
    /// <inheritdoc />
    public async Task<WorkOrderView> GetAsync(
        Guid workOrderId,
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var workOrder = await dbContext.WorkOrders
            .AsNoTracking()
            .Include(item => item.SlaIntervals)
            .SingleOrDefaultAsync(item => item.Id == workOrderId, cancellationToken)
            ?? throw new WorkOrderNotFoundException(workOrderId);

        if (workOrder.ContractorId != organizationId)
        {
            throw new WorkOrderAccessDeniedException(workOrderId);
        }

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
                    interval.StopReason?.ToString()));
    }
}
