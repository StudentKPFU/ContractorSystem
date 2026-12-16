namespace DispatchService.Domain.WorkOrders;

/// <summary>Роль исполнителя в конкретном назначении.</summary>
public enum WorkOrderWorkerRole
{
    /// <summary>Обычный исполнитель.</summary>
    Worker,

    /// <summary>Главный в назначенной группе.</summary>
    LeadWorker,

    /// <summary>Штатный бригадир всей бригады.</summary>
    Foreman,
}
