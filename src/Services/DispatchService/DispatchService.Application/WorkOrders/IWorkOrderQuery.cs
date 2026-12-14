namespace DispatchService.Application.WorkOrders;

/// <summary>Чтение карточки наряда.</summary>
public interface IWorkOrderQuery
{
    /// <summary>Возвращает наряд организации.</summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="organizationId">Организация из токена.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Карточка наряда.</returns>
    /// <exception cref="WorkOrderNotFoundException">Наряд не найден.</exception>
    /// <exception cref="WorkOrderAccessDeniedException">Наряд принадлежит другой организации.</exception>
    Task<WorkOrderView> GetAsync(
        Guid workOrderId,
        Guid organizationId,
        CancellationToken cancellationToken);
}
