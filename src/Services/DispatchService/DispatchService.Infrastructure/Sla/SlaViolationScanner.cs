using Contracts.Common;
using Contracts.Events;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Outbox;
using DispatchService.Domain.WorkOrders;
using DispatchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DispatchService.Infrastructure.Sla;

/// <summary>
/// Находит пропущенные сроки SLA, сохраняет их снапшоты и ставит события в Outbox.
/// </summary>
/// <remarks>
/// Курсор задаёт верхнюю границу уже просмотренного окна сроков. Строка курсора
/// захватывается через <c>FOR UPDATE SKIP LOCKED</c>, поэтому в одном окне работает
/// только одна реплика. Нарушение, событие и сдвиг курсора коммитятся одной транзакцией;
/// уникальный индекс по интервалу остаётся защитой от повторного нарушения.
/// </remarks>
/// <param name="dbContext">Контекст базы Dispatch.</param>
/// <param name="outbox">Запись события в Outbox текущей транзакции.</param>
/// <param name="logger">Журнал сканера.</param>
public sealed class SlaViolationScanner(
    DispatchDbContext dbContext,
    IOutboxWriter outbox,
    ILogger<SlaViolationScanner> logger)
{
    /// <summary>
    /// Выполняет один цикл сканирования до указанного момента.
    /// </summary>
    /// <param name="now">Момент, на который проверяются сроки SLA.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Количество созданных нарушений.</returns>
    public async Task<int> ScanOnceAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        now = now.ToUniversalTime().TruncateToMicroseconds();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Строки курсора может не быть в только что развёрнутой базе. Создаём её внутри
        // транзакции; параллельная реплика получит тот же PK и ничего не сломает.
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO sla_scan_cursor (scanner_name, last_scanned_deadline, updated_at)
             VALUES ({SlaScanCursor.ViolationScannerName}, NULL, {now})
             ON CONFLICT (scanner_name) DO NOTHING
             """,
            cancellationToken);

        var cursors = await dbContext.SlaScanCursors
            .FromSqlRaw(
                "SELECT * FROM sla_scan_cursor WHERE scanner_name = {0} FOR UPDATE SKIP LOCKED",
                SlaScanCursor.ViolationScannerName)
            .ToListAsync(cancellationToken);
        var cursor = cursors.SingleOrDefault();

        if (cursor is null)
        {
            // Курсор держит другая реплика: окно обработает она.
            return 0;
        }

        var lastScannedDeadline = cursor.LastScannedDeadline;
        if (lastScannedDeadline is { } last && now <= last)
        {
            // Часы реплик могут расходиться; курсор никогда не должен откатываться назад.
            return 0;
        }

        var intervals = dbContext.SlaIntervals.Where(interval =>
            !dbContext.SlaViolations.Any(violation => violation.SlaIntervalId == interval.Id));

        if (lastScannedDeadline is { } lowerBound)
        {
            intervals = intervals.Where(interval =>
                (interval.ReactionDeadline > lowerBound && interval.ReactionDeadline <= now)
                || (interval.ResolutionDeadline > lowerBound && interval.ResolutionDeadline <= now));
        }
        else
        {
            intervals = intervals.Where(interval =>
                interval.ReactionDeadline <= now || interval.ResolutionDeadline <= now);
        }

        var candidates = await (
                from interval in intervals
                join workOrder in dbContext.WorkOrders on interval.WorkOrderId equals workOrder.Id
                select new Candidate(interval, workOrder.ContractorId))
            .ToListAsync(cancellationToken);

        var detected = 0;

        foreach (var candidate in candidates)
        {
            var violation = SlaViolation.TryDetect(candidate.Interval, candidate.ContractorId, now);
            if (violation is null)
            {
                continue;
            }

            dbContext.SlaViolations.Add(violation);
            EnqueueEvent(violation, now);
            detected++;
        }

        cursor.Advance(now);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        if (detected > 0)
        {
            logger.LogInformation(
                "SLA-сканер зафиксировал {ViolationCount} нарушений на момент {DetectedAt}.",
                detected,
                now);
        }

        return detected;
    }

    private void EnqueueEvent(SlaViolation violation, DateTimeOffset detectedAt)
    {
        var payload = new SlaViolationDetectedV1
        {
            ViolationId = violation.Id,
            WorkOrderId = violation.WorkOrderId,
            SlaIntervalId = violation.SlaIntervalId,
            ContractorId = violation.ContractorId,
            BreachType = violation.BreachType.ToString(),
            DeadlineAt = violation.DeadlineAt,
            DetectedAt = violation.DetectedAt,
            OverdueMinutes = violation.OverdueMinutes,
        };
        var envelope = EventEnvelope<SlaViolationDetectedV1>.Create(
            payload,
            Guid.CreateVersion7(),
            detectedAt) with
        {
            TenantId = violation.ContractorId,
        };

        outbox.Enqueue(envelope, AggregateTypes.WorkOrder, violation.WorkOrderId.ToString());
    }

    private sealed record Candidate(SlaInterval Interval, Guid ContractorId);
}
