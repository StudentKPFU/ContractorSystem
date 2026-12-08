using DispatchService.Application.Projections;
using DispatchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using DispatchService.Infrastructure.Catalog;

namespace DispatchService.Infrastructure.Projections;

/// <summary>
/// Синхронизирует проекции NSI при старте и периодически сверяет версии.
/// </summary>
/// <remarks>
/// Bootstrap закрывает случай «сервис лежал, пока публиковались версии»: событий за это время
/// он не получил, а проекции нужны сразу. Reconcile закрывает второй случай — событие ушло
/// в DLQ или потерялось. Оба пути идемпотентны: если версия в <c>projection_state</c> не старше,
/// работа не выполняется. Недоступность NSI не валит сервис: проекции остаются на прежней версии.
/// </remarks>
/// <param name="scopeFactory">Фабрика областей зависимостей.</param>
/// <param name="options">Настройки связи с NSI.</param>
/// <param name="logger">Журнал.</param>
public sealed class NsiProjectionSyncService(
    IServiceScopeFactory scopeFactory,
    IOptions<NsiOptions> options,
    ILogger<NsiProjectionSyncService> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            logger.LogInformation("Синхронизация проекций NSI отключена конфигурацией.");

            return;
        }

        await SynchronizeAllAsync(stoppingToken);

        using var timer = new PeriodicTimer(options.Value.ReconcileInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await SynchronizeAllAsync(stoppingToken);
        }
    }

    /// <inheritdoc />
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        // Синхронизация — не критичная для остановки работа: даём ей завершиться штатно.
        await base.StopAsync(cancellationToken);
    }

    private async Task SynchronizeAllAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();

            var synchronizer = scope.ServiceProvider.GetRequiredService<INsiProjectionSynchronizer>();
            var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();

            // Один коммит на весь bootstrap: проекции не должны применяться наполовину.
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

            await synchronizer.SynchronizeAllAsync(cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Сервис останавливается: это не ошибка синхронизации.
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Не удалось синхронизировать проекции NSI: работаем на предыдущей версии.");
        }
    }
}
