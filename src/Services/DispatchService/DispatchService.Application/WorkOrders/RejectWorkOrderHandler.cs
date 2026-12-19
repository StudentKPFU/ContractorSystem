using Contracts.Common;
using Contracts.Events;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Outbox;
using DispatchService.Application.Persistence;
using DispatchService.Domain.Reviews;
using DispatchService.Domain.WorkOrders;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Application.WorkOrders;

/// <summary>
/// Отклоняет наряд организации, останавливает SLA и публикует
/// <c>WorkOrderRejectedByContractor</c> в той же транзакции.
/// </summary>
/// <param name="dbContext">Доступ прикладного слоя к данным Dispatch.</param>
/// <param name="outbox">Запись события в Outbox текущей транзакции.</param>
public sealed class RejectWorkOrderHandler(
    IDispatchDbContext dbContext,
    IOutboxWriter outbox) : IRequestHandler<RejectWorkOrderCommand, WorkOrderStateResult>
{
    private const int MaxAttempts = 2;

    /// <inheritdoc />
    public Task<WorkOrderStateResult> Handle(
        RejectWorkOrderCommand request,
        CancellationToken cancellationToken)
        => ExecuteWithRetryAsync(request, cancellationToken);

    private async Task<WorkOrderStateResult> ExecuteWithRetryAsync(
        RejectWorkOrderCommand request,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            try
            {
                return await HandleCoreAsync(request, cancellationToken);
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxAttempts - 1)
            {
                dbContext.ClearChangeTracker();
            }
            catch (DbUpdateConcurrencyException exception)
            {
                dbContext.ClearChangeTracker();

                throw new WorkOrderStateConflictException(
                    $"Состояние наряда изменилось: {exception.Message}");
            }
        }

        throw new WorkOrderStateConflictException("Не удалось сохранить изменения после конфликта конкурентности.");
    }

    private async Task<WorkOrderStateResult> HandleCoreAsync(
        RejectWorkOrderCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var reason = request.Reason.Trim();

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new WorkOrderValidationException("Причина отказа обязательна.");
        }

        var workOrder = await LoadAsync(request.WorkOrderId, cancellationToken);

        EnsureOrganization(workOrder, request.OrganizationId);

        if (workOrder.Status == WorkOrderStatus.ManualReview && workOrder.RejectedAt is not null)
        {
            return WorkOrderCommandResultMapper.MapState(workOrder);
        }

        if (workOrder.Status != WorkOrderStatus.Assigned)
        {
            throw new WorkOrderStateConflictException(
                $"Нельзя отклонить наряд в состоянии {workOrder.Status}.");
        }

        if (workOrder.ActiveSlaInterval is null)
        {
            throw new WorkOrderStateConflictException(
                $"У назначенного наряда {workOrder.Id} отсутствует активный интервал SLA.");
        }

        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        workOrder.RejectByContractor(request.ActorId, reason, now);

        var kind = workOrder.SourceComplaintId is null
            ? ManualReviewKind.ContractorRejected
            : ManualReviewKind.ResidentDispute;
        string? residentComment = null;
        if (workOrder.SourceComplaintId is { } complaintId)
        {
            residentComment = await dbContext.ResidentComplaints
                .AsNoTracking()
                .Where(complaint => complaint.Id == complaintId)
                .Select(complaint => complaint.Comment)
                .SingleOrDefaultAsync(cancellationToken);
        }

        var manualReview = ManualReview.Open(
            workOrder.Id,
            workOrder.PrimaryIncidentId,
            kind,
            reason,
            residentComment,
            now);
        dbContext.ManualReviews.Add(manualReview);

        var payload = new WorkOrderRejectedByContractorV1
        {
            WorkOrderId = workOrder.Id,
            ContractorId = workOrder.ContractorId,
            RejectedBy = workOrder.RejectedBy!.Value,
            Reason = workOrder.RejectionReason!,
            RejectedAt = workOrder.RejectedAt!.Value,
        };

        var envelope = EventEnvelope<WorkOrderRejectedByContractorV1>.Create(
                payload,
                request.CorrelationId,
                now) with
        {
            ActorId = request.ActorId,
            ActorRole = request.ActorRole,
            TenantId = workOrder.ContractorId,
        };

        outbox.Enqueue(envelope, AggregateTypes.WorkOrder, workOrder.Id.ToString());

        var opened = EventEnvelope<ManualReviewOpenedV1>.Create(
                new ManualReviewOpenedV1
                {
                    ManualReviewId = manualReview.Id,
                    WorkOrderId = workOrder.Id,
                    IncidentId = workOrder.PrimaryIncidentId,
                    Kind = manualReview.Kind.ToString(),
                    Reason = manualReview.Reason,
                    CreatedAt = manualReview.CreatedAt,
                },
                request.CorrelationId,
                now)
            with
        {
            ActorId = request.ActorId,
            ActorRole = request.ActorRole,
            TenantId = workOrder.ContractorId,
            CausationId = envelope.EventId,
        };
        outbox.Enqueue(opened, AggregateTypes.WorkOrder, workOrder.Id.ToString());
        await dbContext.SaveChangesAsync(cancellationToken);

        return WorkOrderCommandResultMapper.MapState(workOrder);
    }

    private async Task<WorkOrder> LoadAsync(Guid workOrderId, CancellationToken cancellationToken)
    {
        var workOrder = await dbContext.WorkOrders
            .Include(item => item.SlaIntervals)
            .SingleOrDefaultAsync(item => item.Id == workOrderId, cancellationToken);

        return workOrder ?? throw new WorkOrderNotFoundException(workOrderId);
    }

    private static void EnsureOrganization(WorkOrder workOrder, Guid organizationId)
    {
        if (workOrder.ContractorId != organizationId)
        {
            throw new WorkOrderAccessDeniedException(workOrder.Id);
        }
    }
}
