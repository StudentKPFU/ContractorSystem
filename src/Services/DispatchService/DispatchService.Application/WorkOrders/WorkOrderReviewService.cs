using Contracts.Common;
using Contracts.Events;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Outbox;
using DispatchService.Application.Persistence;
using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Application.WorkOrders;

/// <summary>
/// Проверяет отчёты о выполнении: принимает или отклоняет их.
/// </summary>
/// <param name="dbContext">Доступ прикладного слоя к данным Dispatch.</param>
/// <param name="outbox">Запись события в Outbox текущей транзакции.</param>
/// <param name="categoryLock">Блокировка категории на время закрытия наряда.</param>
public sealed class WorkOrderReviewService(
    IDispatchDbContext dbContext,
    IOutboxWriter outbox,
    IWorkOrderCategoryLock categoryLock)
{
    /// <summary>Принимает отчёт о выполнении и закрывает наряд.</summary>
    /// <param name="request">Команда принятия.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат принятия отчёта.</returns>
    public Task<WorkOrderCompletionResult> AcceptCompletionAsync(
        AcceptWorkCompletionCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ExecuteReviewAsync(
            () => AcceptCompletionCoreAsync(request, cancellationToken),
            request.WorkOrderId,
            request.CompletionId,
            request.OrganizationId,
            accept: true,
            cancellationToken);
    }

    /// <summary>Отклоняет отчёт о выполнении и возвращает наряд в работу.</summary>
    /// <param name="request">Команда отклонения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат отклонения отчёта.</returns>
    public Task<WorkOrderCompletionResult> RejectCompletionAsync(
        RejectWorkCompletionCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ExecuteReviewAsync(
            () => RejectCompletionCoreAsync(request, cancellationToken),
            request.WorkOrderId,
            request.CompletionId,
            request.OrganizationId,
            accept: false,
            cancellationToken);
    }

    private async Task<WorkOrderCompletionResult> AcceptCompletionCoreAsync(
        AcceptWorkCompletionCommand request,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);

        var categoryCode = await dbContext.WorkOrders
            .AsNoTracking()
            .Where(workOrder => workOrder.Id == request.WorkOrderId)
            .Select(workOrder => workOrder.CategoryCode)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new WorkOrderNotFoundException(request.WorkOrderId);

        // Закрытие и привязка дубликата должны идти по одному порядку. Иначе новый дубликат
        // может попасть в наряд после того, как список incidentIds уже попал в WorkOrderClosed.
        await categoryLock.AcquireAsync(categoryCode, cancellationToken);

        var workOrder = await LoadAsync(request.WorkOrderId, request.OrganizationId, cancellationToken);
        var completion = FindCompletion(workOrder, request.CompletionId);
        var isLatest = IsLatest(workOrder, completion);

        if (completion.Status == WorkCompletionStatus.Accepted
            && workOrder.Status == WorkOrderStatus.Closed
            && workOrder.CloseReason == WorkOrderCloseReason.Resolved
            && isLatest)
        {
            return WorkOrderCommandResultMapper.MapCompletion(workOrder, completion);
        }

        if (completion.Status != WorkCompletionStatus.Submitted
            || workOrder.Status != WorkOrderStatus.CompletionReview
            || !isLatest)
        {
            throw new WorkOrderStateConflictException(
                "Отчёт уже проверен или наряд уже изменил состояние.");
        }

        var assignment = workOrder.CurrentAssignment
            ?? throw new WorkOrderStateConflictException(
                $"У наряда {workOrder.Id} нет активного назначения исполнителей.");

        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        completion.Accept(request.ActorId, now);
        assignment.Complete(now);
        workOrder.Close(WorkOrderCloseReason.Resolved, now);

        var incidentIds = await LoadIncidentIdsAsync(workOrder, cancellationToken);
        var payload = new WorkOrderClosedV1
        {
            WorkOrderId = workOrder.Id,
            IncidentId = workOrder.PrimaryIncidentId,
            IncidentIds = incidentIds,
            ClosedAt = now,
            ClosedBy = request.ActorId,
            CloseReason = WorkOrderCloseReason.Resolved.ToString(),
            AttachmentIds = completion.AttachmentIds,
            CompletionId = completion.Id,
        };

        Enqueue(payload, request.ActorId, request.ActorRole, request.CorrelationId, workOrder, now);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return WorkOrderCommandResultMapper.MapCompletion(workOrder, completion);
    }

    private async Task<WorkOrderCompletionResult> RejectCompletionCoreAsync(
        RejectWorkCompletionCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Comment))
        {
            throw new WorkOrderValidationException("Причина отклонения отчёта обязательна.");
        }

        var comment = request.Comment.Trim();
        var workOrder = await LoadAsync(request.WorkOrderId, request.OrganizationId, cancellationToken);
        var completion = FindCompletion(workOrder, request.CompletionId);
        var isLatest = IsLatest(workOrder, completion);

        if (completion.Status == WorkCompletionStatus.Rejected
            && workOrder.Status == WorkOrderStatus.InProgress
            && isLatest)
        {
            return WorkOrderCommandResultMapper.MapCompletion(workOrder, completion);
        }

        if (completion.Status != WorkCompletionStatus.Submitted
            || workOrder.Status != WorkOrderStatus.CompletionReview
            || !isLatest)
        {
            throw new WorkOrderStateConflictException(
                "Отчёт уже проверен или наряд уже изменил состояние.");
        }

        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        completion.Reject(request.ActorId, comment, now);
        workOrder.ReturnToWork(now);

        var payload = new WorkCompletionRejectedV1
        {
            WorkOrderId = workOrder.Id,
            ReviewedBy = request.ActorId,
            Comments = completion.RejectionComment!,
            ReviewedAt = now,
        };

        Enqueue(payload, request.ActorId, request.ActorRole, request.CorrelationId, workOrder, now);
        await dbContext.SaveChangesAsync(cancellationToken);

        return WorkOrderCommandResultMapper.MapCompletion(workOrder, completion);
    }

    private async Task<WorkOrderCompletionResult> ExecuteReviewAsync(
        Func<Task<WorkOrderCompletionResult>> operation,
        Guid workOrderId,
        Guid completionId,
        Guid organizationId,
        bool accept,
        CancellationToken cancellationToken)
    {
        try
        {
            return await operation();
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.ClearChangeTracker();

            var workOrder = await LoadAsync(workOrderId, organizationId, cancellationToken);
            var completion = FindCompletion(workOrder, completionId);
            var isLatest = IsLatest(workOrder, completion);

            if (accept
                && completion.Status == WorkCompletionStatus.Accepted
                && workOrder.Status == WorkOrderStatus.Closed
                && workOrder.CloseReason == WorkOrderCloseReason.Resolved
                && isLatest)
            {
                return WorkOrderCommandResultMapper.MapCompletion(workOrder, completion);
            }

            if (!accept
                && completion.Status == WorkCompletionStatus.Rejected
                && workOrder.Status == WorkOrderStatus.InProgress
                && isLatest)
            {
                return WorkOrderCommandResultMapper.MapCompletion(workOrder, completion);
            }

            throw new WorkOrderStateConflictException(
                "Отчёт уже получил противоположное решение или состояние наряда изменилось.");
        }
    }

    private async Task<IReadOnlyList<Guid>> LoadIncidentIdsAsync(
        WorkOrder workOrder,
        CancellationToken cancellationToken)
    {
        var linkedIncidentIds = await dbContext.WorkOrderIncidents
            .AsNoTracking()
            .Where(link => link.WorkOrderId == workOrder.Id)
            .Select(link => link.IncidentId)
            .ToListAsync(cancellationToken);

        return
        [
            workOrder.PrimaryIncidentId,
            .. linkedIncidentIds
                .Where(incidentId => incidentId != workOrder.PrimaryIncidentId)
                .Distinct()
                .OrderBy(incidentId => incidentId),
        ];
    }

    private static WorkCompletion FindCompletion(WorkOrder workOrder, Guid completionId)
        => workOrder.Completions.SingleOrDefault(completion => completion.Id == completionId)
           ?? throw new WorkOrderCompletionNotFoundException(workOrder.Id, completionId);

    private static bool IsLatest(WorkOrder workOrder, WorkCompletion completion)
        => workOrder.LatestCompletion?.Id == completion.Id;

    private void Enqueue<TEvent>(
        TEvent payload,
        Guid actorId,
        string actorRole,
        Guid correlationId,
        WorkOrder workOrder,
        DateTimeOffset now)
        where TEvent : class, IEventContract
    {
        var envelope = EventEnvelope<TEvent>.Create(payload, correlationId, now) with
        {
            ActorId = actorId,
            ActorRole = actorRole,
            TenantId = workOrder.ContractorId,
        };

        outbox.Enqueue(envelope, AggregateTypes.WorkOrder, workOrder.Id.ToString());
    }

    private async Task<WorkOrder> LoadAsync(
        Guid workOrderId,
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var workOrder = await dbContext.WorkOrders
            .Include(item => item.SlaIntervals)
            .Include(item => item.Assignments)
                .ThenInclude(assignment => assignment.Workers)
            .Include(item => item.Completions)
                .ThenInclude(completion => completion.Attachments)
            .SingleOrDefaultAsync(item => item.Id == workOrderId, cancellationToken)
            ?? throw new WorkOrderNotFoundException(workOrderId);

        if (workOrder.ContractorId != organizationId)
        {
            throw new WorkOrderAccessDeniedException(workOrderId);
        }

        return workOrder;
    }
}

/// <summary>Обработчик принятия отчёта о выполнении.</summary>
/// <param name="service">Сервис проверки отчётов.</param>
public sealed class AcceptWorkCompletionHandler(WorkOrderReviewService service)
    : MediatR.IRequestHandler<AcceptWorkCompletionCommand, WorkOrderCompletionResult>
{
    /// <inheritdoc />
    public Task<WorkOrderCompletionResult> Handle(
        AcceptWorkCompletionCommand request,
        CancellationToken cancellationToken)
        => service.AcceptCompletionAsync(request, cancellationToken);
}

/// <summary>Обработчик отклонения отчёта о выполнении.</summary>
/// <param name="service">Сервис проверки отчётов.</param>
public sealed class RejectWorkCompletionHandler(WorkOrderReviewService service)
    : MediatR.IRequestHandler<RejectWorkCompletionCommand, WorkOrderCompletionResult>
{
    /// <inheritdoc />
    public Task<WorkOrderCompletionResult> Handle(
        RejectWorkCompletionCommand request,
        CancellationToken cancellationToken)
        => service.RejectCompletionAsync(request, cancellationToken);
}
