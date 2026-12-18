namespace DispatchService.Domain.WorkOrders;

/// <summary>Способ назначения исполнителей внутри организации.</summary>
public enum WorkOrderAssignmentTargetKind
{
    /// <summary>Назначен один исполнитель.</summary>
    Worker,

    /// <summary>Назначена часть бригады или вся бригада с выбранным главным.</summary>
    TeamMembers,

    /// <summary>Назначена вся бригада со штатным бригадиром.</summary>
    WholeCrew,
}
