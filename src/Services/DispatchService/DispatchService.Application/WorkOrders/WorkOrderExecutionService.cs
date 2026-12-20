using Contracts.Common;
using Contracts.Events;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Outbox;
using DispatchService.Application.Persistence;
using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Application.WorkOrders;

/// <summary>
/// Выполняет действия исполнителей: начало работ и отправку отчёта о выполнении.
/// </summary>
/// <param name="dbContext">Доступ прикладного слоя к данным Dispatch.</param>
/// <param name="outbox">Запись события в Outbox текущей транзакции.</param>
public sealed class WorkOrderExecutionService(
    IDispatchDbContext dbContext,
    IOutboxWriter outbox)
{
    private const int MaxAttempts = 2;

    /// <summary>Начинает работы по наряду.</summary>
    /// <param name="request">Команда начала работ.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат перехода наряда в InProgress.</returns>
    public Task<WorkOrderStateResult> StartWorkAsync(
        StartWorkCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ExecuteWithRetryAsync(
            token => StartWorkCoreAsync(request, token),
            cancellationToken);
    }

    /// <summary>Отправляет отчёт о выполнении работ.</summary>
    /// <param name="request">Команда отправки отчёта.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат отправки отчёта о выполнении.</returns>
    public Task<WorkOrderCompletionResult> SubmitCompletionAsync(
        SubmitWorkCompletionCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ExecuteWithRetryAsync(
            token => SubmitCompletionCoreAsync(request, token),
            cancellationToken);
    }

    private async Task<WorkOrderStateResult> StartWorkCoreAsync(
        StartWorkCommand request,
        CancellationToken cancellationToken)
    {
        var workOrder = await LoadAsync(
            request.WorkOrderId,
            request.OrganizationId,
            cancellationToken);

        if (workOrder.Status is not (WorkOrderStatus.Accepted or WorkOrderStatus.InProgress))
        {
            throw new WorkOrderStateConflictException(
                $"Начать работы в состоянии {workOrder.Status} нельзя.");
        }

        var assignment = workOrder.CurrentAssignment
            ?? throw new WorkOrderStateConflictException(
                $"У наряда {workOrder.Id} нет активного назначения исполнителей.");

        EnsureAssigned(assignment, request.ActorId);

        if (workOrder.Status == WorkOrderStatus.InProgress)
        {
            return WorkOrderCommandResultMapper.MapState(workOrder);
        }

        var startedAt = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        var workerIds = assignment.Workers.Count > 1
            ? assignment.Workers
                .OrderBy(worker => worker.WorkerId)
                .Select(worker => worker.WorkerId)
                .ToArray()
            : null;

        workOrder.StartWork(startedAt);

        var payload = new WorkStartedV1
        {
            WorkOrderId = workOrder.Id,
            StartedBy = request.ActorId,
            WorkerIds = workerIds,
            StartedAt = startedAt,
        };

        Enqueue(payload, request.ActorId, request.ActorRole, request.CorrelationId, workOrder, startedAt);
        await dbContext.SaveChangesAsync(cancellationToken);

        return WorkOrderCommandResultMapper.MapState(workOrder);
    }

    private async Task<WorkOrderCompletionResult> SubmitCompletionCoreAsync(
        SubmitWorkCompletionCommand request,
        CancellationToken cancellationToken)
    {
        var attachmentIds = NormalizeAttachmentIds(request.AttachmentIds);
        var note = NormalizeNote(request.Note);
        var workOrder = await LoadAsync(
            request.WorkOrderId,
            request.OrganizationId,
            cancellationToken);

        var assignment = workOrder.CurrentAssignment
            ?? throw new WorkOrderStateConflictException(
                $"У наряда {workOrder.Id} нет активного назначения исполнителей.");

        EnsureAssigned(assignment, request.ActorId);
        EnsureCanSubmitCompletion(assignment, request.ActorId);

        var leadWorkerId = GetLeadWorkerId(assignment);

        if (workOrder.Status == WorkOrderStatus.CompletionReview)
        {
            var latest = workOrder.LatestCompletion;
            if (latest is not null
                && latest.MatchesSubmission(
                    request.ActorId,
                    leadWorkerId,
                    note,
                    attachmentIds))
            {
                return WorkOrderCommandResultMapper.MapLatestCompletion(workOrder);
            }

            throw new WorkOrderStateConflictException(
                "Другой отчёт о выполнении уже находится на проверке.");
        }

        if (workOrder.Status != WorkOrderStatus.InProgress)
        {
            throw new WorkOrderStateConflictException(
                $"Отправить отчёт в состоянии {workOrder.Status} нельзя.");
        }

        if (attachmentIds.Length == 0)
        {
            throw new WorkOrderValidationException("Отчёт должен содержать хотя бы одно вложение.");
        }

        var submittedAt = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        var completion = WorkCompletion.Submit(
            workOrder.Id,
            request.ActorId,
            leadWorkerId,
            note,
            attachmentIds,
            submittedAt);

        workOrder.SubmitCompletion(completion, submittedAt);
        dbContext.WorkCompletions.Add(completion);

        var payload = new WorkCompletionSubmittedV1
        {
            WorkOrderId = workOrder.Id,
            SubmittedBy = request.ActorId,
            LeadWorkerId = leadWorkerId,
            AttachmentIds = completion.AttachmentIds,
            Note = completion.Note,
            SubmittedAt = submittedAt,
        };

        Enqueue(payload, request.ActorId, request.ActorRole, request.CorrelationId, workOrder, submittedAt);
        await dbContext.SaveChangesAsync(cancellationToken);

        return WorkOrderCommandResultMapper.MapCompletion(workOrder, completion);
    }

    private async Task<TResult> ExecuteWithRetryAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            try
            {
                return await operation(cancellationToken);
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

        throw new WorkOrderStateConflictException("Не удалось сохранить действие после конфликта конкурентности.");
    }

    private static Guid[] NormalizeAttachmentIds(IReadOnlyCollection<Guid>? attachmentIds)
    {
        var ids = attachmentIds ?? [];

        if (ids.Count > WorkCompletion.MaxAttachments)
        {
            throw new WorkOrderValidationException(
                $"В отчёте допустимо не больше {WorkCompletion.MaxAttachments} вложений.");
        }

        if (ids.Any(id => id == Guid.Empty))
        {
            throw new WorkOrderValidationException("Идентификатор вложения не может быть пустым.");
        }

        if (ids.Distinct().Count() != ids.Count)
        {
            throw new WorkOrderValidationException("Идентификаторы вложений не должны повторяться.");
        }

        return [.. ids.OrderBy(id => id)];
    }

    private static string? NormalizeNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            return null;
        }

        var normalized = note.Trim();
        if (normalized.Length > WorkCompletion.MaxNoteLength)
        {
            throw new WorkOrderValidationException(
                $"Комментарий к отчёту не должен превышать {WorkCompletion.MaxNoteLength} символов.");
        }

        return normalized;
    }

    private static void EnsureAssigned(WorkOrderAssignment assignment, Guid actorId)
    {
        if (!assignment.Workers.Any(worker => worker.WorkerId == actorId))
        {
            throw new WorkOrderActorNotAssignedException(assignment.WorkOrderId, actorId);
        }
    }

    private static void EnsureCanSubmitCompletion(WorkOrderAssignment assignment, Guid actorId)
    {
        var worker = assignment.Workers.Single(worker => worker.WorkerId == actorId);

        if (worker.Role is WorkOrderWorkerRole.LeadWorker or WorkOrderWorkerRole.Foreman)
        {
            return;
        }

        if (assignment.Workers.Count == 1 && worker.Role == WorkOrderWorkerRole.Worker)
        {
            return;
        }

        throw new WorkOrderCompletionNotAllowedException(assignment.WorkOrderId, actorId);
    }

    private static Guid? GetLeadWorkerId(WorkOrderAssignment assignment)
        => assignment.Workers
            .FirstOrDefault(worker => worker.Role is WorkOrderWorkerRole.LeadWorker or WorkOrderWorkerRole.Foreman)
            ?.WorkerId;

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

/// <summary>Обработчик начала работ.</summary>
/// <param name="service">Сервис выполнения действий.</param>
public sealed class StartWorkHandler(WorkOrderExecutionService service)
    : MediatR.IRequestHandler<StartWorkCommand, WorkOrderStateResult>
{
    /// <inheritdoc />
    public Task<WorkOrderStateResult> Handle(
        StartWorkCommand request,
        CancellationToken cancellationToken)
        => service.StartWorkAsync(request, cancellationToken);
}

/// <summary>Обработчик отправки отчёта о выполнении.</summary>
/// <param name="service">Сервис выполнения действий.</param>
public sealed class SubmitWorkCompletionHandler(WorkOrderExecutionService service)
    : MediatR.IRequestHandler<SubmitWorkCompletionCommand, WorkOrderCompletionResult>
{
    /// <inheritdoc />
    public Task<WorkOrderCompletionResult> Handle(
        SubmitWorkCompletionCommand request,
        CancellationToken cancellationToken)
        => service.SubmitCompletionAsync(request, cancellationToken);
}
