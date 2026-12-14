using Contracts.Common;
using Contracts.Events;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Outbox;
using DispatchService.Application.Persistence;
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
    IOutboxWriter outbox) : IRequestHandler<RejectWorkOrderCommand, WorkOrderView>
{
    /// <inheritdoc />
    public async Task<WorkOrderView> Handle(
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
            return WorkOrderViewMapper.Map(workOrder);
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

        return WorkOrderViewMapper.Map(workOrder);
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
