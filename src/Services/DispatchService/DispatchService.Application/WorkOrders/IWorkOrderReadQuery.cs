namespace DispatchService.Application.WorkOrders;

/// <summary>Чтение списков и карточки наряда с ролевой видимостью.</summary>
public interface IWorkOrderReadQuery
{
    /// <summary>Список нарядов организации для Dispatcher.</summary>
    Task<PagedResult<WorkOrderListItem>> GetDispatcherListAsync(
        WorkOrderListFilter filter,
        WorkOrderActor actor,
        CancellationToken cancellationToken);

    /// <summary>Список собственных задач Worker/Foreman.</summary>
    Task<PagedResult<MyWorkOrderListItem>> GetWorkerListAsync(
        WorkOrderListFilter filter,
        WorkOrderActor actor,
        CancellationToken cancellationToken);

    /// <summary>Список всех нарядов для CityAdmin.</summary>
    Task<PagedResult<WorkOrderListItem>> GetCityAdminListAsync(
        WorkOrderListFilter filter,
        WorkOrderActor actor,
        CancellationToken cancellationToken);

    /// <summary>Карточка наряда с проверкой ролевого доступа.</summary>
    Task<WorkOrderView> GetCardAsync(
        Guid workOrderId,
        WorkOrderActor actor,
        CancellationToken cancellationToken);

    /// <summary>Счётчики вкладок очереди для Dispatcher.</summary>
    Task<WorkOrderSummary> GetDispatcherSummaryAsync(
        WorkOrderActor actor,
        CancellationToken cancellationToken);
}
