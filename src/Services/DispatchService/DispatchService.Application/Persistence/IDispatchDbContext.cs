using DispatchService.Domain.Complaints;
using DispatchService.Domain.Reviews;
using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DispatchService.Application.Persistence;

/// <summary>
/// Доступ прикладного слоя к данным Dispatch.
/// </summary>
/// <remarks>
/// Обработчик сам сохраняет изменения. Event-хэндлер работает внутри явной транзакции
/// Kafka-потребителя, поэтому его <c>SaveChanges</c> не коммитит транзакцию. HTTP-команда
/// сохраняет бизнес-изменение и Outbox одним <c>SaveChanges</c>; при необходимости
/// несколько сохранений выполняются внутри явной транзакции.
/// </remarks>
public interface IDispatchDbContext
{
    /// <summary>Наряды.</summary>
    DbSet<WorkOrder> WorkOrders { get; }

    /// <summary>Связи нарядов с инцидентами.</summary>
    DbSet<WorkOrderIncident> WorkOrderIncidents { get; }

    /// <summary>Интервалы SLA нарядов.</summary>
    DbSet<SlaInterval> SlaIntervals { get; }

    /// <summary>Претензии жителей к результатам работ.</summary>
    DbSet<ResidentComplaint> ResidentComplaints { get; }

    /// <summary>Ручные разборы нарядов мэрией.</summary>
    DbSet<ManualReview> ManualReviews { get; }

    /// <summary>Назначения исполнителей.</summary>
    DbSet<WorkOrderAssignment> WorkOrderAssignments { get; }

    /// <summary>Отчёты о выполнении работ.</summary>
    DbSet<WorkCompletion> WorkCompletions { get; }

    /// <summary>Сохраняет изменения контекста.</summary>
    /// <returns>Количество затронутых строк.</returns>
    int SaveChanges();

    /// <summary>Сохраняет изменения контекста асинхронно.</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Количество затронутых строк.</returns>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Очищает отслеживаемые изменения после конфликта.</summary>
    void ClearChangeTracker();

    /// <summary>Открывает явную транзакцию.</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Транзакция контекста.</returns>
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}
