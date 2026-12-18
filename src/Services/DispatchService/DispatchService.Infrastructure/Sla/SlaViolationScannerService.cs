using Contracts.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DispatchService.Infrastructure.Sla;

/// <summary>
/// Фоновая служба, периодически запускающая сканер нарушений SLA.
/// </summary>
/// <remarks>
/// Первый проход выполняется сразу после старта: простой сервиса не должен скрывать
/// накопившиеся просрочки. Ошибка одного цикла не останавливает службу и не сдвигает
/// курсор: её транзакция откатывается, следующий цикл повторит окно.
/// </remarks>
/// <param name="scopeFactory">Создаёт scope для scoped-зависимостей сканера.</param>
/// <param name="options">Настройки сканера.</param>
/// <param name="logger">Журнал службы.</param>
public sealed class SlaViolationScannerService(
    IServiceScopeFactory scopeFactory,
    IOptions<SlaScannerOptions> options,
    ILogger<SlaViolationScannerService> logger) : BackgroundService
{
    private readonly SlaScannerOptions _options = options.Value;

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "SLA-сканер запущен. Интервал опроса {Interval}.",
                _options.PollInterval);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var scanner = scope.ServiceProvider.GetRequiredService<SlaViolationScanner>();
                var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();

                await scanner.ScanOnceAsync(now, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Сбой цикла SLA-сканера. Повтор через {Interval}.",
                    _options.PollInterval);
            }

            try
            {
                await Task.Delay(_options.PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
