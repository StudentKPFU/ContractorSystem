using FileStorageService.Application.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FileStorageService.Infrastructure.Uploads;

/// <summary>
/// Периодически запускает очистку незавершённых загрузок.
/// </summary>
/// <param name="scopeFactory">Фабрика scoped-зависимостей.</param>
/// <param name="options">Настройки очистки.</param>
/// <param name="logger">Логгер.</param>
public sealed class ExpiredUploadCleanupService(
    IServiceScopeFactory scopeFactory,
    IOptions<FileStorageOptions> options,
    ILogger<ExpiredUploadCleanupService> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = options.Value.CleanupInterval;

        using var timer = new PeriodicTimer(interval);

        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var handler = scope.ServiceProvider.GetRequiredService<CleanupExpiredUploadsHandler>();
                var result = await handler.HandleAsync(stoppingToken).ConfigureAwait(false);

                if (result.Expired > 0 || result.Failed > 0)
                {
                    logger.LogInformation(
                        "Очистка загрузок: закрыто {Expired}, ошибок удаления {Failed}.",
                        result.Expired,
                        result.Failed);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Ошибка фоновой очистки незавершённых загрузок.");
            }
        }
    }
}
