namespace DispatchService.Domain.WorkOrders;

/// <summary>
/// Участник назначения исполнителей.
/// </summary>
/// <remarks>
/// Хранит только идентификатор и роль на момент назначения. Имя сотрудника и состав бригады
/// остаются в проекциях NSI и могут измениться после назначения.
/// </remarks>
public sealed class WorkOrderWorker
{
    private WorkOrderWorker()
    {
        // Для EF Core.
    }

    /// <summary>Назначение, к которому относится участник.</summary>
    public Guid AssignmentId { get; private set; }

    /// <summary>Идентификатор сотрудника (<c>employeeId</c> из LDAP/NSI).</summary>
    public Guid WorkerId { get; private set; }

    /// <summary>Роль сотрудника в назначении.</summary>
    public WorkOrderWorkerRole Role { get; private set; }

    /// <summary>Момент назначения.</summary>
    public DateTimeOffset AssignedAt { get; private set; }

    internal static WorkOrderWorker Create(
        Guid assignmentId,
        Guid workerId,
        WorkOrderWorkerRole role,
        DateTimeOffset assignedAt)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(assignmentId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(workerId, Guid.Empty);

        return new WorkOrderWorker
        {
            AssignmentId = assignmentId,
            WorkerId = workerId,
            Role = role,
            AssignedAt = assignedAt,
        };
    }
}
