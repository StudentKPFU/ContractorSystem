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
    /// <returns>Карточка наряда с активным назначением.</returns>
    public Task<WorkOrderView> AssignToWorkerAsync(
        AssignWorkOrderToWorkerCommand request,
        CancellationToken cancellationToken)
        => ExecuteWithRetryAsync(
            token => AssignToWorkerCoreAsync(request, token),
            cancellationToken);

    private async Task<WorkOrderView> AssignToWorkerCoreAsync(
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
                ? WorkOrderViewMapper.Map(workOrder)
                : throw new WorkOrderStateConflictException(
                    "У наряда уже есть активное назначение с другим составом.");
        }

        var worker = await roster.FindWorkerAsync(request.WorkerId, request.OrganizationId, cancellationToken)
            ?? throw new WorkOrderValidationException("Исполнитель не найден в организации наряда.");

        if (!IsAssignable(worker))
        {
            throw new WorkOrderValidationException(
                "Исполнитель неактивен или не может быть назначен исполнителем.");
        }

        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        var assignment = WorkOrderAssignment.AssignToWorker(
            workOrder.Id,
            workOrder.ContractorId,
            worker.Id,
            now);

        workOrder.AssignWorkers(assignment, now);
        dbContext.WorkOrderAssignments.Add(assignment);

        var payload = new WorkOrderAssignedToWorkerV1
        {
            WorkOrderId = workOrder.Id,
            ContractorId = workOrder.ContractorId,
            WorkerId = worker.Id,
            TeamId = assignment.TeamId,
            AssignedAt = now,
        };

        Enqueue(payload, request, workOrder, now);
        await dbContext.SaveChangesAsync(cancellationToken);

        return WorkOrderViewMapper.Map(workOrder);
    }

    /// <summary>Назначает наряд части бригады с главным.</summary>
    /// <param name="request">Команда назначения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Карточка наряда с активным назначением.</returns>
    public Task<WorkOrderView> AssignToTeamMembersAsync(
        AssignWorkOrderToTeamMembersCommand request,
        CancellationToken cancellationToken)
        => ExecuteWithRetryAsync(
            token => AssignToTeamMembersCoreAsync(request, token),
            cancellationToken);

    private async Task<WorkOrderView> AssignToTeamMembersCoreAsync(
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
                ? WorkOrderViewMapper.Map(workOrder)
                : throw new WorkOrderStateConflictException(
                    "У наряда уже есть активное назначение с другим составом.");
        }

        var team = await roster.FindTeamAsync(request.TeamId, request.OrganizationId, cancellationToken)
            ?? throw new WorkOrderValidationException("Бригада не найдена в организации наряда.");

        if (!team.IsActive)
        {
            throw new WorkOrderValidationException("Бригада неактивна.");
        }

        var activeMembers = GetActiveMembers(team);
        foreach (var workerId in workerIds)
        {
            if (!activeMembers.TryGetValue(workerId, out var worker))
            {
                throw new WorkOrderValidationException(
                    "Исполнитель не является активным участником выбранной бригады.");
            }

            if (workerId == request.LeadWorkerId && !worker.CanBeLead)
            {
                throw new WorkOrderValidationException("Выбранный главный не может быть главным.");
            }
        }

        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        var assignment = WorkOrderAssignment.AssignToTeamMembers(
            workOrder.Id,
            workOrder.ContractorId,
            team.Id,
            workerIds,
            request.LeadWorkerId,
            now);

        workOrder.AssignWorkers(assignment, now);
        dbContext.WorkOrderAssignments.Add(assignment);

        var payload = new WorkOrderAssignedToTeamMembersV1
        {
            WorkOrderId = workOrder.Id,
            ContractorId = workOrder.ContractorId,
            TeamId = team.Id,
            WorkerIds = workerIds,
            LeadWorkerId = request.LeadWorkerId,
            AssignedAt = now,
        };

        Enqueue(payload, request, workOrder, now);
        await dbContext.SaveChangesAsync(cancellationToken);

        return WorkOrderViewMapper.Map(workOrder);
    }

    /// <summary>Назначает наряд всей бригаде со штатным бригадиром.</summary>
    /// <param name="request">Команда назначения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Карточка наряда с активным назначением.</returns>
    public Task<WorkOrderView> AssignToWholeCrewAsync(
        AssignWorkOrderToWholeCrewCommand request,
        CancellationToken cancellationToken)
        => ExecuteWithRetryAsync(
            token => AssignToWholeCrewCoreAsync(request, token),
            cancellationToken);

    private async Task<WorkOrderView> AssignToWholeCrewCoreAsync(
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
                ? WorkOrderViewMapper.Map(workOrder)
                : throw new WorkOrderStateConflictException(
                    "У наряда уже есть активное назначение с другим составом.");
        }

        var team = await roster.FindTeamAsync(request.TeamId, request.OrganizationId, cancellationToken)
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

        var workerIds = activeMembers.Keys.OrderBy(workerId => workerId).ToArray();
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        var assignment = WorkOrderAssignment.AssignToWholeCrew(
            workOrder.Id,
            workOrder.ContractorId,
            team.Id,
            foremanId,
            workerIds,
            now);

        workOrder.AssignWorkers(assignment, now);
        dbContext.WorkOrderAssignments.Add(assignment);

        var payload = new WorkOrderAssignedToWholeCrewV1
        {
            WorkOrderId = workOrder.Id,
            ContractorId = workOrder.ContractorId,
            TeamId = team.Id,
            ForemanId = foremanId,
            WorkerIds = workerIds,
            AssignedAt = now,
        };

        Enqueue(payload, request, workOrder, now);
        await dbContext.SaveChangesAsync(cancellationToken);

        return WorkOrderViewMapper.Map(workOrder);
    }

    private async Task<WorkOrderView> ExecuteWithRetryAsync(
        Func<CancellationToken, Task<WorkOrderView>> operation,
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

    private async Task<WorkOrder> LoadAsync(
        Guid workOrderId,
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var workOrder = await dbContext.WorkOrders
            .Include(item => item.SlaIntervals)
            .Include(item => item.Assignments)
             .ThenInclude(assignment => assignment.Workers)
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
        Guid[] workerIds,
        Guid leadWorkerId)
        => assignment.TargetKind == WorkOrderAssignmentTargetKind.TeamMembers
           && assignment.TeamId == teamId
           && assignment.Workers.Count == workerIds.Length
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
    : MediatR.IRequestHandler<AssignWorkOrderToWorkerCommand, WorkOrderView>
{
    /// <inheritdoc />
    public Task<WorkOrderView> Handle(
        AssignWorkOrderToWorkerCommand request,
        CancellationToken cancellationToken)
        => service.AssignToWorkerAsync(request, cancellationToken);
}

/// <summary>Обработчик назначения части бригады с главным.</summary>
/// <param name="service">Сервис назначения.</param>
public sealed class AssignWorkOrderToTeamMembersHandler(WorkOrderAssignmentService service)
    : MediatR.IRequestHandler<AssignWorkOrderToTeamMembersCommand, WorkOrderView>
{
    /// <inheritdoc />
    public Task<WorkOrderView> Handle(
        AssignWorkOrderToTeamMembersCommand request,
        CancellationToken cancellationToken)
        => service.AssignToTeamMembersAsync(request, cancellationToken);
}

/// <summary>Обработчик назначения всей бригаде.</summary>
/// <param name="service">Сервис назначения.</param>
public sealed class AssignWorkOrderToWholeCrewHandler(WorkOrderAssignmentService service)
    : MediatR.IRequestHandler<AssignWorkOrderToWholeCrewCommand, WorkOrderView>
{
    /// <inheritdoc />
    public Task<WorkOrderView> Handle(
        AssignWorkOrderToWholeCrewCommand request,
        CancellationToken cancellationToken)
        => service.AssignToWholeCrewAsync(request, cancellationToken);
}
