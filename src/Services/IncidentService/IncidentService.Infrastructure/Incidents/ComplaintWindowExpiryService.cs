using Contracts.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IncidentService.Infrastructure.Incidents;

/// <summary>
/// Фоновая служба автозакрытия инцидентов по истечении семидневного окна.
/// </summary>
/// <param name="scopeFactory">Создаёт scope для scoped-зависимостей обработчика.</param>
/// <param name="options">Настройки опроса и размера порции.</param>
/// <param name="logger">Журнал службы.</param>
public sealed class ComplaintWindowExpiryService(
    IServiceScopeFactory scopeFactory,
    IOptions<ComplaintWindowOptions> options,
    ILogger<ComplaintWindowExpiryService> logger) : BackgroundService
{
    private readonly ComplaintWindowOptions _options = options.Value;

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Сканер окон подтверждения запущен. Интервал опроса {Interval}.",
                _options.PollInterval);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                int processed;

                do
                {
                    using var scope = scopeFactory.CreateScope();
                    var processor = scope.ServiceProvider.GetRequiredService<ComplaintWindowExpiryProcessor>();
                    var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
                    processed = await processor.ExpireDueAsync(now, stoppingToken);
                }
                while (processed == _options.BatchSize && !stoppingToken.IsCancellationRequested);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Сбой сканера окон подтверждения. Повтор через {Interval}.",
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
