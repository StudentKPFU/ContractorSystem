using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Application.Persistence;

/// <summary>
/// Доступ прикладного слоя к данным Dispatch.
/// </summary>
/// <remarks>
/// Интерфейс намеренно не содержит <c>SaveChanges</c>: event-хэндлеры работают в транзакции
/// фонового потребителя, а HTTP-команды сохраняет транзакционный behavior MediatR
/// в инфраструктуре. Так Application-обработчик не может случайно закоммитить часть работы
/// в обход транзакции и Outbox.
/// </remarks>
public interface IDispatchDbContext
{
    /// <summary>Наряды.</summary>
    DbSet<WorkOrder> WorkOrders { get; }

    /// <summary>Связи нарядов с инцидентами.</summary>
    DbSet<WorkOrderIncident> WorkOrderIncidents { get; }
}
