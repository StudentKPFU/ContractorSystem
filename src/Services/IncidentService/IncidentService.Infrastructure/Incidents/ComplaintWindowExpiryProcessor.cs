using Contracts.Common;
using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Messaging.Outbox;
using IncidentService.Domain.Incidents;
using IncidentService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IncidentService.Infrastructure.Incidents;

/// <summary>
/// Закрывает истёкшие окна подтверждения и публикует <c>IncidentClosed</c> в Outbox.
/// </summary>
/// <remarks>
/// Окна захватываются через <c>FOR UPDATE SKIP LOCKED</c>: несколько реплик безопасно
/// разбирают одну очередь. Строка остаётся <c>Open</c>, только пока решение жителя ещё
/// возможно; после закрытия она больше не попадает в выборку.
/// </remarks>
/// <param name="dbContext">Контекст базы Incident.</param>
/// <param name="outbox">Запись события в Outbox текущей транзакции.</param>
/// <param name="options">Настройки batch-размера.</param>
/// <param name="logger">Журнал сканера.</param>
public sealed class ComplaintWindowExpiryProcessor(
    IncidentDbContext dbContext,
    IOutboxWriter outbox,
    IOptions<ComplaintWindowOptions> options,
    ILogger<ComplaintWindowExpiryProcessor> logger)
{
    private readonly ComplaintWindowOptions _options = options.Value;

    /// <summary>Закрывает ближайшую порцию окон, срок которых наступил к <paramref name="now"/>.</summary>
    /// <param name="now">Момент проверки.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Количество закрытых окон.</returns>
    public async Task<int> ExpireDueAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        now = now.ToUniversalTime().TruncateToMicroseconds();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var windows = await dbContext.ComplaintWindows
            .FromSqlInterpolated(
                $"""
                 SELECT * FROM incident_complaint_window
                 WHERE status = 'Open' AND expires_at <= {now}
                 ORDER BY expires_at, id
                 LIMIT {_options.BatchSize}
                 FOR UPDATE SKIP LOCKED
                 """)
            .ToListAsync(cancellationToken);

        var expired = 0;

        foreach (var window in windows)
        {
            var incident = await dbContext.Incidents
                .SingleOrDefaultAsync(item => item.Id == window.IncidentId, cancellationToken);

            if (incident is null || incident.Status != IncidentStatus.AwaitingResident)
            {
                logger.LogWarning(
                    "Окно {WindowId} истекло, но инцидент {IncidentId} не ожидает решения жителя; окно не закрыто.",
                    window.Id,
                    window.IncidentId);
                continue;
            }

            if (!window.Expire(now))
            {
                continue;
            }

            incident.CloseByTimeout(now);

            var payload = new IncidentClosedV1
            {
                IncidentId = incident.Id,
                CloseReason = incident.CloseReason!.Value.ToString(),
                ClosedBy = null,
                ClosedAt = now,
            };
            var envelope = EventEnvelope<IncidentClosedV1>.Create(
                payload,
                Guid.CreateVersion7(),
                now);
            outbox.Enqueue(envelope, AggregateTypes.Incident, incident.Id.ToString());
            expired++;
        }

        if (expired > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            logger.LogInformation(
                "Автозакрыто инцидентов по истечении окна подтверждения: {Count}.",
                expired);
        }

        return expired;
    }
}
