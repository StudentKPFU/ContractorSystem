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
/// Принимает наряд организации и публикует <c>WorkOrderAccepted</c> в той же транзакции.
/// </summary>
/// <param name="dbContext">Доступ прикладного слоя к данным Dispatch.</param>
/// <param name="outbox">Запись события в Outbox текущей транзакции.</param>
public sealed class AcceptWorkOrderHandler(
    IDispatchDbContext dbContext,
    IOutboxWriter outbox) : IRequestHandler<AcceptWorkOrderCommand, WorkOrderStateResult>
{
    private const int MaxAttempts = 2;

    /// <inheritdoc />
    public Task<WorkOrderStateResult> Handle(
        AcceptWorkOrderCommand request,
        CancellationToken cancellationToken)
        => ExecuteWithRetryAsync(request, cancellationToken);

    private async Task<WorkOrderStateResult> ExecuteWithRetryAsync(
        AcceptWorkOrderCommand request,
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
        AcceptWorkOrderCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var workOrder = await LoadAsync(request.WorkOrderId, cancellationToken);

        EnsureOrganization(workOrder, request.OrganizationId);

        if (workOrder.Status == WorkOrderStatus.Accepted)
        {
            return WorkOrderCommandResultMapper.MapState(workOrder);
        }

        if (workOrder.Status != WorkOrderStatus.Assigned)
        {
            throw new WorkOrderStateConflictException(
                $"Нельзя принять наряд в состоянии {workOrder.Status}.");
        }

        if (workOrder.ActiveSlaInterval is null)
        {
            throw new WorkOrderStateConflictException(
                $"У назначенного наряда {workOrder.Id} отсутствует активный интервал SLA.");
        }

        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        workOrder.Accept(request.ActorId, now);

        var payload = new WorkOrderAcceptedV1
        {
            WorkOrderId = workOrder.Id,
            ContractorId = workOrder.ContractorId,
            AcceptedBy = workOrder.AcceptedBy!.Value,
            AcceptedAt = workOrder.AcceptedAt!.Value,
        };

        var envelope = EventEnvelope<WorkOrderAcceptedV1>.Create(payload, request.CorrelationId, now) with
        {
            ActorId = request.ActorId,
            ActorRole = request.ActorRole,
            TenantId = workOrder.ContractorId,
        };

        outbox.Enqueue(envelope, AggregateTypes.WorkOrder, workOrder.Id.ToString());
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
