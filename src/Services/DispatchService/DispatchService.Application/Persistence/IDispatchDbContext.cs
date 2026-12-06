using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Application.Persistence;

/// <summary>
/// Доступ прикладного слоя к данным Dispatch.
/// </summary>
/// <remarks>
/// Интерфейс намеренно не содержит <c>SaveChanges</c>: коммит выполняет вход — фоновый
/// потребитель событий сейчас, контроллер или сканер позже. Так обработчик не может
/// случайно закоммитить часть работы в обход транзакции и Outbox.
/// </remarks>
public interface IDispatchDbContext
{
    /// <summary>Наряды.</summary>
    DbSet<WorkOrder> WorkOrders { get; }

    /// <summary>Связи нарядов с инцидентами.</summary>
    DbSet<WorkOrderIncident> WorkOrderIncidents { get; }
}
