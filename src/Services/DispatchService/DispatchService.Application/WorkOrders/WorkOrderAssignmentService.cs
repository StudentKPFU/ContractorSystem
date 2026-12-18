using Contracts.Common;
using Contracts.Events;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Outbox;
using DispatchService.Application.Assignments;
using DispatchService.Application.Persistence;
using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;

namespace DispatchService.Application.WorkOrders;

/// <summary>
/// Выполняет первичное назначение исполнителей и публикует событие в Outbox.
/// </summary>
/// <param name="dbContext">Доступ прикладного слоя к данным Dispatch.</param>
/// <param name="outbox">Запись события в Outbox текущей транзакции.</param>
/// <param name="roster">Локальные проекции сотрудников и бригад.</param>
public sealed class WorkOrderAssignmentService(
    IDispatchDbContext dbContext,
    IOutboxWriter outbox,
    IAssigneeRosterQuery roster)
{
    private const string WorkerRole = "Worker";
    private const string ForemanRole = "Foreman";
    private const int MaxAttempts = 2;
    private const string UniqueViolationSqlState = "23505";

    /// <summary>Назначает наряд одному исполнителю.</summary>
    /// <param name="request">Команда назначения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат назначения исполнителей.</returns>
    public Task<WorkOrderAssignmentResult> AssignToWorkerAsync(
        AssignWorkOrderToWorkerCommand request,
        CancellationToken cancellationToken)
        => ExecuteWithRetryAsync(
            token => AssignToWorkerCoreAsync(request, token),
            cancellationToken);

    private async Task<WorkOrderAssignmentResult> AssignToWorkerCoreAsync(
        AssignWorkOrderToWorkerCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.WorkerId == Guid.Empty)
        {
            throw new WorkOrderValidationException("Не указан исполнитель.");
        }

        var workOrder = await LoadAsync(request.WorkOrderId, request.OrganizationId, cancellationToken);
        EnsureCanAssign(workOrder);

        if (workOrder.CurrentAssignment is { } active)
        {
            return IsSameWorkerAssignment(active, request.WorkerId)
                ? WorkOrderCommandResultMapper.MapAssignment(workOrder)
                : throw new WorkOrderStateConflictException(
                    "У наряда уже есть активное назначение с другим составом.");
        }

        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        var assignment = await BuildWorkerAssignmentAsync(
            workOrder,
            request.WorkerId,
            now,
            cancellationToken);

        workOrder.AssignWorkers(assignment, now);
        dbContext.WorkOrderAssignments.Add(assignment);

        var payload = new WorkOrderAssignedToWorkerV1
        {
            WorkOrderId = workOrder.Id,
            ContractorId = workOrder.ContractorId,
            WorkerId = assignment.Workers.Single().WorkerId,
            TeamId = assignment.TeamId,
            AssignedAt = now,
        };

        Enqueue(payload, request, workOrder, now);
        await dbContext.SaveChangesAsync(cancellationToken);

        return WorkOrderCommandResultMapper.MapAssignment(workOrder);
    }

    /// <summary>Назначает наряд части бригады с главным.</summary>
    /// <param name="request">Команда назначения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат назначения исполнителей.</returns>
    public Task<WorkOrderAssignmentResult> AssignToTeamMembersAsync(
        AssignWorkOrderToTeamMembersCommand request,
        CancellationToken cancellationToken)
        => ExecuteWithRetryAsync(
            token => AssignToTeamMembersCoreAsync(request, token),
            cancellationToken);

    private async Task<WorkOrderAssignmentResult> AssignToTeamMembersCoreAsync(
        AssignWorkOrderToTeamMembersCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.TeamId == Guid.Empty || request.LeadWorkerId == Guid.Empty)
        {
            throw new WorkOrderValidationException("Не указаны бригада или главный.");
        }

        if (request.WorkerIds.Count == 0)
        {
            throw new WorkOrderValidationException("Не указаны исполнители.");
        }

        if (request.WorkerIds.Distinct().Count() != request.WorkerIds.Count)
        {
            throw new WorkOrderValidationException("Исполнители не должны повторяться.");
        }

        var workerIds = request.WorkerIds.OrderBy(workerId => workerId).ToArray();
        if (!workerIds.Contains(request.LeadWorkerId))
        {
            throw new WorkOrderValidationException("Главный должен входить в список исполнителей.");
        }

        var workOrder = await LoadAsync(request.WorkOrderId, request.OrganizationId, cancellationToken);
        EnsureCanAssign(workOrder);

        if (workOrder.CurrentAssignment is { } active)
        {
            return IsSameTeamMembersAssignment(active, request.TeamId, workerIds, request.LeadWorkerId)
                ? WorkOrderCommandResultMapper.MapAssignment(workOrder)
                : throw new WorkOrderStateConflictException(
                    "У наряда уже есть активное назначение с другим составом.");
        }

        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        var assignment = await BuildTeamMembersAssignmentAsync(
            workOrder,
            request.TeamId,
            workerIds,
            request.LeadWorkerId,
            now,
            cancellationToken);

        workOrder.AssignWorkers(assignment, now);
        dbContext.WorkOrderAssignments.Add(assignment);

        var payload = new WorkOrderAssignedToTeamMembersV1
        {
            WorkOrderId = workOrder.Id,
            ContractorId = workOrder.ContractorId,
            TeamId = assignment.TeamId!.Value,
            WorkerIds = workerIds,
            LeadWorkerId = request.LeadWorkerId,
            AssignedAt = now,
        };

        Enqueue(payload, request, workOrder, now);
        await dbContext.SaveChangesAsync(cancellationToken);

        return WorkOrderCommandResultMapper.MapAssignment(workOrder);
    }

    /// <summary>Назначает наряд всей бригаде со штатным бригадиром.</summary>
    /// <param name="request">Команда назначения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат назначения исполнителей.</returns>
    public Task<WorkOrderAssignmentResult> AssignToWholeCrewAsync(
        AssignWorkOrderToWholeCrewCommand request,
        CancellationToken cancellationToken)
        => ExecuteWithRetryAsync(
            token => AssignToWholeCrewCoreAsync(request, token),
            cancellationToken);

    private async Task<WorkOrderAssignmentResult> AssignToWholeCrewCoreAsync(
        AssignWorkOrderToWholeCrewCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.TeamId == Guid.Empty)
        {
            throw new WorkOrderValidationException("Не указана бригада.");
        }

        var workOrder = await LoadAsync(request.WorkOrderId, request.OrganizationId, cancellationToken);
        EnsureCanAssign(workOrder);

        if (workOrder.CurrentAssignment is { } active)
        {
            return IsSameWholeCrewAssignment(active, request.TeamId)
                ? WorkOrderCommandResultMapper.MapAssignment(workOrder)
                : throw new WorkOrderStateConflictException(
                    "У наряда уже есть активное назначение с другим составом.");
        }

        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        var assignment = await BuildWholeCrewAssignmentAsync(
            workOrder,
            request.TeamId,
            now,
            cancellationToken);
        var foremanId = assignment.Workers.Single(worker => worker.Role == WorkOrderWorkerRole.Foreman).WorkerId;
        var workerIds = assignment.Workers
            .OrderBy(worker => worker.WorkerId)
            .Select(worker => worker.WorkerId)
            .ToArray();

        workOrder.AssignWorkers(assignment, now);
        dbContext.WorkOrderAssignments.Add(assignment);

        var payload = new WorkOrderAssignedToWholeCrewV1
        {
            WorkOrderId = workOrder.Id,
            ContractorId = workOrder.ContractorId,
            TeamId = assignment.TeamId!.Value,
            ForemanId = foremanId,
            WorkerIds = workerIds,
            AssignedAt = now,
        };

        Enqueue(payload, request, workOrder, now);
        await dbContext.SaveChangesAsync(cancellationToken);

        return WorkOrderCommandResultMapper.MapAssignment(workOrder);
    }

    /// <summary>Переназначает наряд другому исполнителю.</summary>
    /// <param name="request">Команда переназначения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат переназначения исполнителей.</returns>
    public Task<WorkOrderAssignmentResult> ReassignToWorkerAsync(
        ReassignWorkOrderToWorkerCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.WorkerId == Guid.Empty)
        {
            throw new WorkOrderValidationException("Не указан исполнитель.");
        }

        return ReassignAsync(
            request.WorkOrderId,
            new ReassignmentComposition(
                WorkOrderAssignmentTargetKind.Worker,
                TeamId: null,
                WorkerIds: [request.WorkerId],
                LeadWorkerId: null),
            request.ActorId,
            request.OrganizationId,
            request.ActorRole,
            request.CorrelationId,
            cancellationToken);
    }

    /// <summary>Переназначает наряд на часть бригады с новым главным.</summary>
    /// <param name="request">Команда переназначения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат переназначения исполнителей.</returns>
    public Task<WorkOrderAssignmentResult> ReassignToTeamMembersAsync(
        ReassignWorkOrderToTeamMembersCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.TeamId == Guid.Empty || request.LeadWorkerId == Guid.Empty)
        {
            throw new WorkOrderValidationException("Не указаны бригада или главный.");
        }

        if (request.WorkerIds is null || request.WorkerIds.Count == 0)
        {
            throw new WorkOrderValidationException("Не указаны исполнители.");
        }

        if (request.WorkerIds.Distinct().Count() != request.WorkerIds.Count)
        {
            throw new WorkOrderValidationException("Исполнители не должны повторяться.");
        }

        var workerIds = request.WorkerIds.OrderBy(workerId => workerId).ToArray();
        if (!workerIds.Contains(request.LeadWorkerId))
        {
            throw new WorkOrderValidationException("Главный должен входить в список исполнителей.");
        }

        return ReassignAsync(
            request.WorkOrderId,
            new ReassignmentComposition(
                WorkOrderAssignmentTargetKind.TeamMembers,
                TeamId: request.TeamId,
                WorkerIds: workerIds,
                LeadWorkerId: request.LeadWorkerId),
            request.ActorId,
            request.OrganizationId,
            request.ActorRole,
            request.CorrelationId,
            cancellationToken);
    }

    /// <summary>Переназначает наряд на всю бригаду.</summary>
    /// <param name="request">Команда переназначения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат переназначения исполнителей.</returns>
    public Task<WorkOrderAssignmentResult> ReassignToWholeCrewAsync(
        ReassignWorkOrderToWholeCrewCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.TeamId == Guid.Empty)
        {
            throw new WorkOrderValidationException("Не указана бригада.");
        }

        return ReassignAsync(
            request.WorkOrderId,
            new ReassignmentComposition(
                WorkOrderAssignmentTargetKind.WholeCrew,
                TeamId: request.TeamId,
                WorkerIds: [],
                LeadWorkerId: null),
            request.ActorId,
            request.OrganizationId,
            request.ActorRole,
            request.CorrelationId,
            cancellationToken);
    }

    private async Task<WorkOrderAssignmentResult> ReassignAsync(
        Guid workOrderId,
        ReassignmentComposition composition,
        Guid actorId,
        Guid organizationId,
        string actorRole,
        Guid correlationId,
        CancellationToken cancellationToken)
    {
        Guid? originalAssignmentId = null;

        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var workOrder = await LoadAsync(workOrderId, organizationId, cancellationToken);
            EnsureCanReassign(workOrder);

            var current = workOrder.CurrentAssignment
                ?? throw new WorkOrderStateConflictException(
                    $"У наряда {workOrder.Id} нет активного назначения исполнителей.");

            if (IsSameComposition(current, composition))
            {
                return WorkOrderCommandResultMapper.MapAssignment(workOrder);
            }

            if (originalAssignmentId is null)
            {
                originalAssignmentId = current.Id;
            }
            else if (current.Id != originalAssignmentId)
            {
                throw new WorkOrderStateConflictException(
                    "Активное назначение уже изменено другим запросом.");
            }

            var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
            var replacement = await BuildReplacementAssignmentAsync(
                workOrder,
                composition,
                now,
                cancellationToken);

            await using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
            try
            {
                workOrder.SupersedeCurrentAssignment(now);
                await dbContext.SaveChangesAsync(cancellationToken);

                workOrder.AddReplacementAssignment(replacement);
                dbContext.WorkOrderAssignments.Add(replacement);

                var payload = CreateReassignedPayload(replacement, now);
                EnqueueCore(payload, actorId, actorRole, correlationId, workOrder, now);

                await dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return WorkOrderCommandResultMapper.MapAssignment(workOrder);
            }
            catch (Exception exception) when (IsRetryableConflict(exception))
            {
                await transaction.RollbackAsync(cancellationToken);
                dbContext.ClearChangeTracker();

                if (attempt == MaxAttempts - 1)
                {
                    throw new WorkOrderStateConflictException(
                        "Не удалось переназначить исполнителей после конфликта конкурентности.");
                }
            }
        }

        throw new WorkOrderStateConflictException("Не удалось переназначить исполнителей.");
    }

    private async Task<WorkOrderAssignment> BuildReplacementAssignmentAsync(
        WorkOrder workOrder,
        ReassignmentComposition composition,
        DateTimeOffset now,
        CancellationToken cancellationToken)
        => composition.TargetKind switch
        {
            WorkOrderAssignmentTargetKind.Worker => await BuildWorkerAssignmentAsync(
                workOrder,
                composition.WorkerIds[0],
                now,
                cancellationToken),
            WorkOrderAssignmentTargetKind.TeamMembers => await BuildTeamMembersAssignmentAsync(
                workOrder,
                composition.TeamId!.Value,
                composition.WorkerIds,
                composition.LeadWorkerId!.Value,
                now,
                cancellationToken),
            WorkOrderAssignmentTargetKind.WholeCrew => await BuildWholeCrewAssignmentAsync(
                workOrder,
                composition.TeamId!.Value,
                now,
                cancellationToken),
            _ => throw new InvalidOperationException(
                $"Неизвестный способ назначения {composition.TargetKind}."),
        };

    private static WorkOrderWorkersReassignedV1 CreateReassignedPayload(
        WorkOrderAssignment assignment,
        DateTimeOffset now)
    {
        var workers = assignment.Workers
            .OrderBy(worker => worker.WorkerId)
            .ToArray();
        var leadWorkerId = workers
            .FirstOrDefault(worker => worker.Role is WorkOrderWorkerRole.LeadWorker or WorkOrderWorkerRole.Foreman)
            ?.WorkerId;

        return new WorkOrderWorkersReassignedV1
        {
            WorkOrderId = assignment.WorkOrderId,
            WorkerIds = [.. workers.Select(worker => worker.WorkerId)],
            LeadWorkerId = leadWorkerId,
            TeamId = assignment.TeamId,
            ReassignedAt = now,
        };
    }

    private static bool IsSameComposition(
        WorkOrderAssignment current,
        ReassignmentComposition composition)
        => composition.TargetKind switch
        {
            WorkOrderAssignmentTargetKind.Worker => IsSameWorkerAssignment(
                current,
                composition.WorkerIds[0]),
            WorkOrderAssignmentTargetKind.TeamMembers => IsSameTeamMembersAssignment(
                current,
                composition.TeamId!.Value,
                composition.WorkerIds,
                composition.LeadWorkerId!.Value),
            WorkOrderAssignmentTargetKind.WholeCrew => IsSameWholeCrewAssignment(
                current,
                composition.TeamId!.Value),
            _ => false,
        };

    private static bool IsRetryableConflict(Exception exception)
        => exception is DbUpdateConcurrencyException || IsUniqueConflict(exception);

    private async Task<WorkOrderAssignmentResult> ExecuteWithRetryAsync(
        Func<CancellationToken, Task<WorkOrderAssignmentResult>> operation,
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
            catch (Exception exception) when (attempt < MaxAttempts - 1 && IsUniqueConflict(exception))
            {
                dbContext.ClearChangeTracker();
            }
            catch (Exception exception) when (IsUniqueConflict(exception))
            {
                dbContext.ClearChangeTracker();

                throw new WorkOrderStateConflictException(
                    "Активное назначение наряда уже создано другим запросом.");
            }
        }

        throw new WorkOrderStateConflictException("Не удалось сохранить назначение после конфликта.");
    }

    private static bool IsUniqueConflict(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is DbException databaseException
                && databaseException.SqlState == UniqueViolationSqlState)
            {
                return true;
            }
        }

        return false;
    }

    private static Dictionary<Guid, AssigneeWorker> GetActiveMembers(AssigneeTeam team)
        => team.Members
            .Where(member => member.IsActive && member.LeftAt is null && member.Worker is not null)
            .Select(member => member.Worker!)
            .Where(IsAssignable)
            .GroupBy(worker => worker.Id)
            .ToDictionary(group => group.Key, group => group.First());

    private static bool IsAssignable(AssigneeWorker worker)
        => worker.IsActive && worker.Role is WorkerRole or ForemanRole;

    private async Task<WorkOrderAssignment> BuildWorkerAssignmentAsync(
        WorkOrder workOrder,
        Guid workerId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var worker = await roster.FindWorkerAsync(workerId, workOrder.ContractorId, cancellationToken)
            ?? throw new WorkOrderValidationException("Исполнитель не найден в организации наряда.");

        if (!IsAssignable(worker))
        {
            throw new WorkOrderValidationException(
                "Исполнитель неактивен или не может быть назначен исполнителем.");
        }

        return WorkOrderAssignment.AssignToWorker(
            workOrder.Id,
            workOrder.ContractorId,
            worker.Id,
            now);
    }

    private async Task<WorkOrderAssignment> BuildTeamMembersAssignmentAsync(
        WorkOrder workOrder,
        Guid teamId,
        IReadOnlyList<Guid> workerIds,
        Guid leadWorkerId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var team = await roster.FindTeamAsync(teamId, workOrder.ContractorId, cancellationToken)
            ?? throw new WorkOrderValidationException("Бригада не найдена в организации наряда.");

        if (!team.IsActive)
        {
            throw new WorkOrderValidationException("Бригада неактивна.");
        }

        var normalizedWorkerIds = workerIds
            .OrderBy(workerId => workerId)
            .ToArray();
        var activeMembers = GetActiveMembers(team);

        foreach (var workerId in normalizedWorkerIds)
        {
            if (!activeMembers.TryGetValue(workerId, out var worker))
            {
                throw new WorkOrderValidationException(
                    "Исполнитель не является активным участником выбранной бригады.");
            }

            if (workerId == leadWorkerId && !worker.CanBeLead)
            {
                throw new WorkOrderValidationException("Выбранный главный не может быть главным.");
            }
        }

        return WorkOrderAssignment.AssignToTeamMembers(
            workOrder.Id,
            workOrder.ContractorId,
            team.Id,
            normalizedWorkerIds,
            leadWorkerId,
            now);
    }

    private async Task<WorkOrderAssignment> BuildWholeCrewAssignmentAsync(
        WorkOrder workOrder,
        Guid teamId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var team = await roster.FindTeamAsync(teamId, workOrder.ContractorId, cancellationToken)
            ?? throw new WorkOrderValidationException("Бригада не найдена в организации наряда.");

        if (!team.IsActive)
        {
            throw new WorkOrderValidationException("Бригада неактивна.");
        }

        if (team.ForemanWorkerId is not { } foremanId)
        {
            throw new WorkOrderValidationException("У бригады нет штатного бригадира.");
        }

        var activeMembers = GetActiveMembers(team);
        if (!activeMembers.ContainsKey(foremanId))
        {
            throw new WorkOrderValidationException("Штатный бригадир не является активным участником бригады.");
        }

        var workerIds = activeMembers.Keys
            .OrderBy(workerId => workerId)
            .ToArray();

        return WorkOrderAssignment.AssignToWholeCrew(
            workOrder.Id,
            workOrder.ContractorId,
            team.Id,
            foremanId,
            workerIds,
            now);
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

    private static void EnsureCanAssign(WorkOrder workOrder)
    {
        if (workOrder.Status != WorkOrderStatus.Accepted)
        {
            throw new WorkOrderStateConflictException(
                $"Назначить исполнителей в состоянии {workOrder.Status} нельзя.");
        }
    }

    private static void EnsureCanReassign(WorkOrder workOrder)
    {
        if (workOrder.Status is not (WorkOrderStatus.Accepted or WorkOrderStatus.InProgress))
        {
            throw new WorkOrderStateConflictException(
                $"Переназначить исполнителей в состоянии {workOrder.Status} нельзя.");
        }
    }

    private sealed record ReassignmentComposition(
        WorkOrderAssignmentTargetKind TargetKind,
        Guid? TeamId,
        IReadOnlyList<Guid> WorkerIds,
        Guid? LeadWorkerId);

    private void Enqueue<TEvent>(
        TEvent payload,
        AssignWorkOrderToWorkerCommand request,
        WorkOrder workOrder,
        DateTimeOffset now)
        where TEvent : class, IEventContract
        => EnqueueCore(payload, request.ActorId, request.ActorRole, request.CorrelationId, workOrder, now);

    private void Enqueue<TEvent>(
        TEvent payload,
        AssignWorkOrderToTeamMembersCommand request,
        WorkOrder workOrder,
        DateTimeOffset now)
        where TEvent : class, IEventContract
        => EnqueueCore(payload, request.ActorId, request.ActorRole, request.CorrelationId, workOrder, now);

    private void Enqueue<TEvent>(
        TEvent payload,
        AssignWorkOrderToWholeCrewCommand request,
        WorkOrder workOrder,
        DateTimeOffset now)
        where TEvent : class, IEventContract
        => EnqueueCore(payload, request.ActorId, request.ActorRole, request.CorrelationId, workOrder, now);

    private void EnqueueCore<TEvent>(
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

    private static bool IsSameWorkerAssignment(WorkOrderAssignment assignment, Guid workerId)
        => assignment.TargetKind == WorkOrderAssignmentTargetKind.Worker
           && assignment.TeamId is null
           && assignment.Workers.Count == 1
           && assignment.Workers.Single().WorkerId == workerId
           && assignment.Workers.Single().Role == WorkOrderWorkerRole.Worker;

    private static bool IsSameTeamMembersAssignment(
        WorkOrderAssignment assignment,
        Guid teamId,
        IReadOnlyList<Guid> workerIds,
        Guid leadWorkerId)
        => assignment.TargetKind == WorkOrderAssignmentTargetKind.TeamMembers
           && assignment.TeamId == teamId
           && assignment.Workers.Count == workerIds.Count
           && workerIds.All(workerId => assignment.Workers.Any(worker =>
               worker.WorkerId == workerId
               && worker.Role == (workerId == leadWorkerId
                   ? WorkOrderWorkerRole.LeadWorker
                   : WorkOrderWorkerRole.Worker)));

    private static bool IsSameWholeCrewAssignment(
        WorkOrderAssignment assignment,
        Guid teamId)
        => assignment.TargetKind == WorkOrderAssignmentTargetKind.WholeCrew
           && assignment.TeamId == teamId
           && assignment.Workers.Count > 0
           && assignment.Workers.Count(worker => worker.Role == WorkOrderWorkerRole.Foreman) == 1
           && assignment.Workers.All(worker =>
               worker.Role is WorkOrderWorkerRole.Worker or WorkOrderWorkerRole.Foreman);
}

/// <summary>Обработчик назначения одному исполнителю.</summary>
/// <param name="service">Сервис назначения.</param>
public sealed class AssignWorkOrderToWorkerHandler(WorkOrderAssignmentService service)
    : MediatR.IRequestHandler<AssignWorkOrderToWorkerCommand, WorkOrderAssignmentResult>
{
    /// <inheritdoc />
    public Task<WorkOrderAssignmentResult> Handle(
        AssignWorkOrderToWorkerCommand request,
        CancellationToken cancellationToken)
        => service.AssignToWorkerAsync(request, cancellationToken);
}

/// <summary>Обработчик назначения части бригады с главным.</summary>
/// <param name="service">Сервис назначения.</param>
public sealed class AssignWorkOrderToTeamMembersHandler(WorkOrderAssignmentService service)
    : MediatR.IRequestHandler<AssignWorkOrderToTeamMembersCommand, WorkOrderAssignmentResult>
{
    /// <inheritdoc />
    public Task<WorkOrderAssignmentResult> Handle(
        AssignWorkOrderToTeamMembersCommand request,
        CancellationToken cancellationToken)
        => service.AssignToTeamMembersAsync(request, cancellationToken);
}

/// <summary>Обработчик назначения всей бригаде.</summary>
/// <param name="service">Сервис назначения.</param>
public sealed class AssignWorkOrderToWholeCrewHandler(WorkOrderAssignmentService service)
    : MediatR.IRequestHandler<AssignWorkOrderToWholeCrewCommand, WorkOrderAssignmentResult>
{
    /// <inheritdoc />
    public Task<WorkOrderAssignmentResult> Handle(
        AssignWorkOrderToWholeCrewCommand request,
        CancellationToken cancellationToken)
        => service.AssignToWholeCrewAsync(request, cancellationToken);
}

/// <summary>Обработчик переназначения другому исполнителю.</summary>
/// <param name="service">Сервис назначения.</param>
public sealed class ReassignWorkOrderToWorkerHandler(WorkOrderAssignmentService service)
    : MediatR.IRequestHandler<ReassignWorkOrderToWorkerCommand, WorkOrderAssignmentResult>
{
    /// <inheritdoc />
    public Task<WorkOrderAssignmentResult> Handle(
        ReassignWorkOrderToWorkerCommand request,
        CancellationToken cancellationToken)
        => service.ReassignToWorkerAsync(request, cancellationToken);
}

/// <summary>Обработчик переназначения на часть бригады с новым главным.</summary>
/// <param name="service">Сервис назначения.</param>
public sealed class ReassignWorkOrderToTeamMembersHandler(WorkOrderAssignmentService service)
    : MediatR.IRequestHandler<ReassignWorkOrderToTeamMembersCommand, WorkOrderAssignmentResult>
{
    /// <inheritdoc />
    public Task<WorkOrderAssignmentResult> Handle(
        ReassignWorkOrderToTeamMembersCommand request,
        CancellationToken cancellationToken)
        => service.ReassignToTeamMembersAsync(request, cancellationToken);
}

/// <summary>Обработчик переназначения на всю бригаду.</summary>
/// <param name="service">Сервис назначения.</param>
public sealed class ReassignWorkOrderToWholeCrewHandler(WorkOrderAssignmentService service)
    : MediatR.IRequestHandler<ReassignWorkOrderToWholeCrewCommand, WorkOrderAssignmentResult>
{
    /// <inheritdoc />
    public Task<WorkOrderAssignmentResult> Handle(
        ReassignWorkOrderToWholeCrewCommand request,
        CancellationToken cancellationToken)
        => service.ReassignToWholeCrewAsync(request, cancellationToken);
}
