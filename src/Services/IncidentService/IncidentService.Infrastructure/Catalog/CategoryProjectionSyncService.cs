using IncidentService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IncidentService.Infrastructure.Catalog;

/// <summary>
/// Синхронизирует локальную проекцию категорий NSI при старте и по таймеру.
/// </summary>
/// <remarks>
/// Категории нужны для проверки при регистрации обращения, поэтому проекция живёт в базе
/// Incident: проверка не зависит от доступности NSI. Недоступность справочника не валит
/// сервис — остаётся предыдущая версия.
/// </remarks>
/// <param name="scopeFactory">Фабрика областей зависимостей.</param>
/// <param name="options">Настройки синхронизации.</param>
/// <param name="logger">Журнал.</param>
public sealed class CategoryProjectionSyncService(
    IServiceScopeFactory scopeFactory,
    IOptions<NsiCatalogOptions> options,
    ILogger<CategoryProjectionSyncService> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            logger.LogInformation("Синхронизация категорий NSI отключена конфигурацией.");
            return;
        }

        await SynchronizeAsync(stoppingToken);

        using var timer = new PeriodicTimer(options.Value.SyncInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await SynchronizeAsync(stoppingToken);
        }
    }

    private async Task SynchronizeAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();

            var client = scope.ServiceProvider.GetRequiredService<NsiCatalogClient>();
            var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();

            var remote = await client.GetVersionAsync(cancellationToken);
            var state = await dbContext.CategoryProjectionStates
                .AsNoTracking()
                .SingleOrDefaultAsync(item => item.Scope == "Categories", cancellationToken);

            if (state is not null && state.Version >= remote.Version)
            {
                return;
            }

            var categories = await client.GetCategoriesAsync(remote.Version, cancellationToken);

            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

            foreach (var entry in dbContext.ChangeTracker.Entries<CategoryProjection>().ToList())
            {
                entry.State = EntityState.Detached;
            }

            await dbContext.CategoryProjections.ExecuteDeleteAsync(cancellationToken);
            dbContext.CategoryProjections.AddRange(categories.Select(category => new CategoryProjection
            {
                Code = category.Code,
                Name = category.Name,
                IsActive = category.IsActive,
            }));

            var current = await dbContext.CategoryProjectionStates
                .SingleOrDefaultAsync(item => item.Scope == "Categories", cancellationToken);

            if (current is null)
            {
                current = new CategoryProjectionState { Scope = "Categories" };
                dbContext.CategoryProjectionStates.Add(current);
            }

            current.Version = remote.Version;
            current.Checksum = remote.Checksum;
            current.SyncedAt = remote.PublishedAt;

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            logger.LogInformation("Проекция категорий обновлена до версии {Version} ({Count} записей).",
                remote.Version, categories.Count);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Сервис останавливается.
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Не удалось синхронизировать категории NSI: работаем на предыдущей версии.");
        }
    }
}
