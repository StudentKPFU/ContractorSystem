namespace DispatchService.Domain.WorkOrders;

/// <summary>
/// Назначение исполнителей внутри организации, ответственной за наряд.
/// </summary>
/// <remarks>
/// Назначение является снимком состава на момент команды: изменения NSI-проекций после него
/// не переписывают строки. При активном назначении в наряде может быть только одна строка
/// <see cref="WorkOrderAssignmentStatus.Assigned"/>; это дополнительно защищено
/// частичным уникальным индексом в PostgreSQL.
/// </remarks>
public sealed class WorkOrderAssignment
{
    private readonly List<WorkOrderWorker> _workers = [];

    private WorkOrderAssignment()
    {
        // Для EF Core.
    }

    /// <summary>Идентификатор назначения.</summary>
    public Guid Id { get; private set; }

    /// <summary>Наряд, к которому относится назначение.</summary>
    public Guid WorkOrderId { get; private set; }

    /// <summary>Организация, в которой назначены исполнители.</summary>
    public Guid ContractorId { get; private set; }

    /// <summary>Бригада, если назначение выполнено по бригаде.</summary>
    public Guid? TeamId { get; private set; }

    /// <summary>Способ назначения.</summary>
    public WorkOrderAssignmentTargetKind TargetKind { get; private set; }

    /// <summary>Состояние назначения.</summary>
    public WorkOrderAssignmentStatus Status { get; private set; }

    /// <summary>Момент назначения.</summary>
    public DateTimeOffset AssignedAt { get; private set; }

    /// <summary>Момент закрытия назначения при переназначении или отмене.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>Участники назначения.</summary>
    public IReadOnlyCollection<WorkOrderWorker> Workers => _workers;

    /// <summary>Признак активного назначения.</summary>
    public bool IsActive => Status == WorkOrderAssignmentStatus.Assigned;

    /// <summary>Назначает наряд одному исполнителю.</summary>
    /// <param name="workOrderId">Наряд.</param>
    /// <param name="contractorId">Организация наряда.</param>
    /// <param name="workerId">Сотрудник.</param>
    /// <param name="assignedAt">Момент назначения.</param>
    /// <returns>Новое активное назначение.</returns>
    public static WorkOrderAssignment AssignToWorker(
        Guid workOrderId,
        Guid contractorId,
        Guid workerId,
        DateTimeOffset assignedAt)
        => Create(
            workOrderId: workOrderId,
            contractorId: contractorId,
            teamId: null,
            targetKind: WorkOrderAssignmentTargetKind.Worker,
            workerIds: [workerId],
            leadWorkerId: null,
            foremanId: null,
            assignedAt: assignedAt);

    /// <summary>Назначает наряд части бригады или всей бригаде с выбранным главным.</summary>
    /// <param name="workOrderId">Наряд.</param>
    /// <param name="contractorId">Организация наряда.</param>
    /// <param name="teamId">Бригада.</param>
    /// <param name="workerIds">Назначенные сотрудники, включая главного.</param>
    /// <param name="leadWorkerId">Главный назначенной группы.</param>
    /// <param name="assignedAt">Момент назначения.</param>
    /// <returns>Новое активное назначение.</returns>
    public static WorkOrderAssignment AssignToTeamMembers(
        Guid workOrderId,
        Guid contractorId,
        Guid teamId,
        IReadOnlyCollection<Guid> workerIds,
        Guid leadWorkerId,
        DateTimeOffset assignedAt)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(teamId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(leadWorkerId, Guid.Empty);

        return Create(
            workOrderId: workOrderId,
            contractorId: contractorId,
            teamId: teamId,
            targetKind: WorkOrderAssignmentTargetKind.TeamMembers,
            workerIds: workerIds,
            leadWorkerId: leadWorkerId,
            foremanId: null,
            assignedAt: assignedAt);
    }

    /// <summary>Назначает наряд всей бригаде со штатным бригадиром.</summary>
    /// <param name="workOrderId">Наряд.</param>
    /// <param name="contractorId">Организация наряда.</param>
    /// <param name="teamId">Бригада.</param>
    /// <param name="foremanId">Штатный бригадир.</param>
    /// <param name="workerIds">Все активные участники, включая бригадира.</param>
    /// <param name="assignedAt">Момент назначения.</param>
    /// <returns>Новое активное назначение.</returns>
    public static WorkOrderAssignment AssignToWholeCrew(
        Guid workOrderId,
        Guid contractorId,
        Guid teamId,
        Guid foremanId,
        IReadOnlyCollection<Guid> workerIds,
        DateTimeOffset assignedAt)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(teamId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(foremanId, Guid.Empty);

        return Create(
            workOrderId: workOrderId,
            contractorId: contractorId,
            teamId: teamId,
            targetKind: WorkOrderAssignmentTargetKind.WholeCrew,
            workerIds: workerIds,
            leadWorkerId: null,
            foremanId: foremanId,
            assignedAt: assignedAt);
    }

    /// <summary>Закрывает активное назначение как заменённое.</summary>
    /// <param name="now">Момент закрытия.</param>
    public void Supersede(DateTimeOffset now)
    {
        if (Status != WorkOrderAssignmentStatus.Assigned)
        {
            throw new InvalidOperationException(
                $"Закрыть назначение в состоянии {Status} нельзя.");
        }

        Status = WorkOrderAssignmentStatus.Superseded;
        ClosedAt = now;
    }

    /// <summary>Завершает активное назначение выполненной работой.</summary>
    /// <param name="now">Момент завершения.</param>
    public void Complete(DateTimeOffset now)
    {
        if (Status != WorkOrderAssignmentStatus.Assigned)
        {
            throw new InvalidOperationException(
                $"Завершить назначение в состоянии {Status} нельзя.");
        }

        Status = WorkOrderAssignmentStatus.Completed;
        ClosedAt = now;
    }

    private static WorkOrderAssignment Create(
        Guid workOrderId,
        Guid contractorId,
        Guid? teamId,
        WorkOrderAssignmentTargetKind targetKind,
        IReadOnlyCollection<Guid> workerIds,
        Guid? leadWorkerId,
        Guid? foremanId,
        DateTimeOffset assignedAt)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(workOrderId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(contractorId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(workerIds);

        if (workerIds.Count == 0)
        {
            throw new ArgumentException("Назначение должно содержать хотя бы одного исполнителя.", nameof(workerIds));
        }

        if (workerIds.Any(workerId => workerId == Guid.Empty))
        {
            throw new ArgumentException("Идентификатор исполнителя не может быть пустым.", nameof(workerIds));
        }

        if (workerIds.Distinct().Count() != workerIds.Count)
        {
            throw new ArgumentException("Идентификаторы исполнителей не должны повторяться.", nameof(workerIds));
        }

        if (leadWorkerId is { } lead && !workerIds.Contains(lead))
        {
            throw new ArgumentException("Главный должен входить в список исполнителей.", nameof(leadWorkerId));
        }

        if (foremanId is { } foreman && !workerIds.Contains(foreman))
        {
            throw new ArgumentException("Бригадир должен входить в список исполнителей.", nameof(foremanId));
        }

        var assignment = new WorkOrderAssignment
        {
            Id = Guid.CreateVersion7(),
            WorkOrderId = workOrderId,
            ContractorId = contractorId,
            TeamId = teamId,
            TargetKind = targetKind,
            Status = WorkOrderAssignmentStatus.Assigned,
            AssignedAt = assignedAt,
        };

        foreach (var workerId in workerIds)
        {
            var role = workerId == leadWorkerId
                ? WorkOrderWorkerRole.LeadWorker
                : workerId == foremanId
                    ? WorkOrderWorkerRole.Foreman
                    : WorkOrderWorkerRole.Worker;

            assignment._workers.Add(WorkOrderWorker.Create(assignment.Id, workerId, role, assignedAt));
        }

        return assignment;
    }
}
