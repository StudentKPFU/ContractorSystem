using DispatchService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Integration.Tests.WorkOrders;

/// <summary>
/// Одна база для тестов определения дубликатов.
/// </summary>
/// <remarks>
/// Между тестами очищаются только используемые ими таблицы. Это дешевле, чем создавать
/// отдельную базу и новый пул Npgsql на каждый сценарий.
/// </remarks>
/// <param name="postgres">Общий контейнер PostgreSQL.</param>
public sealed class WorkOrderDuplicateFixture(PostgresFixture postgres) : IAsyncLifetime
{
    private string _connectionString = string.Empty;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_duplicates_{Guid.CreateVersion7():N}",
            CancellationToken.None);

        await using var dbContext = CreateContext();
        await dbContext.Database.MigrateAsync();
    }

    /// <inheritdoc />
    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>Создаёт контекст базы Dispatch.</summary>
    /// <returns>Новый контекст; освобождает его вызывающий код.</returns>
    public DispatchDbContext CreateContext()
        => new(new DbContextOptionsBuilder<DispatchDbContext>()
            .UseNpgsql(_connectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options);

    /// <summary>Очищает состояние предыдущего сценария.</summary>
    public async Task ResetAsync()
    {
        await using var dbContext = CreateContext();
        await dbContext.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE resident_complaint, work_order, outbox, category_projection RESTART IDENTITY CASCADE");
    }
}
