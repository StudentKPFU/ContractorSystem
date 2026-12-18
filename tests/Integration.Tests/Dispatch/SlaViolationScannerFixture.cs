using DispatchService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integration.Tests.Dispatch;

/// <summary>
/// Одна база и один экземпляр приложения для всех тестов SLA-сканера.
/// </summary>
/// <remarks>
/// Каждый новый экземпляр <see cref="DispatchApiFactory"/> открывает свой пул Npgsql,
/// который остаётся в процессе после освобождения приложения. Чтобы не множить такие
/// пулы, тесты сканера делят одну базу, а состояние между тестами очищают
/// <see cref="ResetAsync"/>.
/// </remarks>
public sealed class SlaViolationScannerFixture(PostgresFixture postgres) : IAsyncLifetime
{
    /// <summary>Приложение Dispatch с применёнными миграциями.</summary>
    internal DispatchApiFactory Factory { get; private set; } = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_sla_scan_{Guid.CreateVersion7():N}",
            CancellationToken.None);
        Factory = new DispatchApiFactory(connectionString);
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
    }

    /// <summary>Удаляет данные предыдущего теста и сбрасывает курсор сканера.</summary>
    public async Task ResetAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE work_order, outbox, sla_scan_cursor, sla_violation RESTART IDENTITY CASCADE");
    }
}
