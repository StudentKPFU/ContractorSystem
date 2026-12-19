using Contracts.Common;
using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Messaging.Outbox;
using IncidentService.Application.Incidents;
using IncidentService.Domain.Incidents;
using IncidentService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IncidentService.Infrastructure.Incidents;

/// <summary>
/// Применяет подтверждение или претензию жителя в одной транзакции с Inbox и Outbox.
/// </summary>
/// <remarks>
/// Последнее окно инцидента блокируется через <c>FOR UPDATE</c>: тот же замок использует
/// сканер автозакрытия. Поэтому гонка «решение жителя против истечения срока» заканчивается
/// либо решением, либо закрытием по таймауту, но не двумя событиями сразу.
/// </remarks>
/// <param name="dbContext">Контекст базы Incident.</param>
/// <param name="outbox">Запись события в Outbox текущей транзакции.</param>
public sealed class ResidentDecisionHandler(
    IncidentDbContext dbContext,
    IOutboxWriter outbox) : IResidentDecisionHandler
{
    /// <inheritdoc />
    public Task<ResidentDecisionResult> ConfirmAsync(
        Guid incidentId,
        Guid residentId,
        Guid correlationId,
        CancellationToken cancellationToken = default)
        => HandleAsync(
            incidentId,
            residentId,
            ResidentDecisionType.Confirmed,
            comment: null,
            correlationId,
            cancellationToken);

    /// <inheritdoc />
    public Task<ResidentDecisionResult> RejectAsync(
        Guid incidentId,
        Guid residentId,
        string comment,
        Guid correlationId,
        CancellationToken cancellationToken = default)
        => HandleAsync(
            incidentId,
            residentId,
            ResidentDecisionType.Rejected,
            comment,
            correlationId,
            cancellationToken);

    private async Task<ResidentDecisionResult> HandleAsync(
        Guid incidentId,
        Guid residentId,
        ResidentDecisionType decision,
        string? comment,
        Guid correlationId,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var incident = await dbContext.Incidents
            .SingleOrDefaultAsync(item => item.Id == incidentId, cancellationToken) ?? throw new IncidentNotFoundException("Инцидент не найден.");
        var residentIdInDb = await dbContext.Reports
            .AsNoTracking()
            .Where(report => report.Id == incident.ReportId)
            .Select(report => (Guid?)report.ResidentId)
            .SingleOrDefaultAsync(cancellationToken);
        if (residentIdInDb != residentId)
        {
            throw new IncidentNotFoundException("Инцидент не найден.");
        }

        var windows = await dbContext.ComplaintWindows
            .FromSqlInterpolated(
                $"""
                 SELECT * FROM incident_complaint_window
                 WHERE incident_id = {incidentId}
                 ORDER BY opened_at DESC, id DESC
                 LIMIT 1
                 FOR UPDATE
                 """)
            .ToListAsync(cancellationToken);
        var window = windows.SingleOrDefault()
            ?? throw new ResidentDecisionConflictException("У инцидента нет окна подтверждения.");

        var expectedStatus = decision == ResidentDecisionType.Confirmed
            ? ComplaintWindowStatus.Confirmed
            : ComplaintWindowStatus.Rejected;

        if (window.Status == expectedStatus)
        {
            return BuildResult(incident, window);
        }

        if (window.Status != ComplaintWindowStatus.Open)
        {
            throw new ResidentDecisionConflictException(
                $"Окно подтверждения уже закрыто в состоянии {window.Status}.");
        }

        if (now >= window.ExpiresAt)
        {
            throw new ResidentDecisionConflictException("Срок подтверждения истёк.");
        }

        var decisionRecord = ResidentDecision.Record(
            window,
            residentId,
            decision,
            comment,
            now);
        dbContext.ResidentDecisions.Add(decisionRecord);

        if (decision == ResidentDecisionType.Confirmed)
        {
            window.Confirm(now);
            incident.ConfirmByResident(now);
            EnqueueIncidentClosed(incident, residentId, now, correlationId);
        }
        else
        {
            window.Reject(now);
            incident.RejectByResident(now);
            EnqueueResidentRejection(incident, window, decisionRecord, residentId, now, correlationId);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return BuildResult(incident, window);
    }

    private void EnqueueIncidentClosed(
        Incident incident,
        Guid residentId,
        DateTimeOffset closedAt,
        Guid correlationId)
    {
        var payload = new IncidentClosedV1
        {
            IncidentId = incident.Id,
            CloseReason = IncidentCloseReason.ResidentConfirmed.ToString(),
            ClosedBy = residentId,
            ClosedAt = closedAt,
        };
        var envelope = EventEnvelope<IncidentClosedV1>.Create(payload, correlationId, closedAt) with
        {
            ActorId = residentId,
            ActorRole = "Resident",
        };

        outbox.Enqueue(envelope, AggregateTypes.Incident, incident.Id.ToString());
    }

    private void EnqueueResidentRejection(
        Incident incident,
        IncidentComplaintWindow window,
        ResidentDecision decision,
        Guid residentId,
        DateTimeOffset decidedAt,
        Guid correlationId)
    {
        var payload = new ResidentDecisionReceivedV1
        {
            IncidentId = incident.Id,
            SourceWorkOrderId = window.SourceWorkOrderId,
            ResidentId = residentId,
            Decision = ResidentDecisionType.Rejected.ToString(),
            Comment = decision.Comment,
            DecidedAt = decidedAt,
        };
        var envelope = EventEnvelope<ResidentDecisionReceivedV1>.Create(payload, correlationId, decidedAt) with
        {
            ActorId = residentId,
            ActorRole = "Resident",
        };

        outbox.Enqueue(envelope, AggregateTypes.Incident, incident.Id.ToString());
    }

    private static ResidentDecisionResult BuildResult(
        Incident incident,
        IncidentComplaintWindow window)
        => new(
            incident.Id,
            incident.Status.ToString(),
            incident.CloseReason?.ToString(),
            incident.ClosedAt,
            new ComplaintWindowView(
                window.Id,
                window.SourceWorkOrderId,
                window.Status.ToString(),
                window.OpenedAt,
                window.ExpiresAt,
                window.ClosedAt));
}
