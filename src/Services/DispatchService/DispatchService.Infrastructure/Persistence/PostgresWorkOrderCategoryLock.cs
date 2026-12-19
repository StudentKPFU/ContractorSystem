using DispatchService.Application.WorkOrders;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Infrastructure.Persistence;

/// <summary>
/// Транзакционная advisory-блокировка PostgreSQL по коду категории.
/// </summary>
/// <remarks>
/// Один и тот же ключ сериализует обработку <c>IncidentCreated</c> и закрытие наряда.
/// Блокировка снимается автоматически при завершении транзакции; таблицы и миграции
/// для неё не нужны.
/// </remarks>
/// <param name="dbContext">Контекст базы данных Dispatch.</param>
public sealed class PostgresWorkOrderCategoryLock(DispatchDbContext dbContext) : IWorkOrderCategoryLock
{
    /// <inheritdoc />
    public async Task AcquireAsync(string categoryCode, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryCode);

        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Транзакционная блокировка категории требует активной транзакции базы данных.");
        }

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({categoryCode}, 0))",
            cancellationToken);
    }
}
