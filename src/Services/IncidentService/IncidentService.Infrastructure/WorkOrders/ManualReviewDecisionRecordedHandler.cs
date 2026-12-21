using Contracts.Common;
using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Kafka;
using Contracts.Messaging.Outbox;
using IncidentService.Domain.Incidents;
using IncidentService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IncidentService.Infrastructure.WorkOrders;

/// <summary>Закрывает инциденты по решению мэрии.</summary>
/// <param name="dbContext">Контекст базы Incident.</param>
/// <param name="outbox">Запись события в Outbox текущей транзакции.</param>
/// <param name="logger">Журнал.</param>
public sealed class ManualReviewDecisionRecordedHandler(
    IncidentDbContext dbContext,
    IOutboxWriter outbox,
    ILogger<ManualReviewDecisionRecordedHandler> logger) : IEventHandler<ManualReviewDecisionRecordedV1>
{
    /// <inheritdoc />
    public async Task HandleAsync(
        EventEnvelope<ManualReviewDecisionRecordedV1> envelope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        var payload = envelope.Payload;
        if (payload.Decision is not ("ConfirmCompletion" or "CancelIncident"))
        {
            return;
        }

        var incidentIds = payload.IncidentIds.Distinct().ToArray();
        var incidents = await dbContext.Incidents
            .Where(incident => incidentIds.Contains(incident.Id))
            .ToListAsync(cancellationToken);
        if (incidents.Count != incidentIds.Length)
        {
            var missing = incidentIds.Except(incidents.Select(incident => incident.Id));
            throw new InvalidOperationException(
                $"ManualReviewDecisionRecorded {payload.ManualReviewId}: не найдены инциденты {string.Join(", ", missing)}.");
        }

        foreach (var incident in incidents)
        {
            if (incident.Status is IncidentStatus.Closed or IncidentStatus.Cancelled)
            {
                continue;
            }

            if (incident.Status == IncidentStatus.AwaitingResident)
            {
                logger.LogWarning(
                    "Инцидент {IncidentId} ожидает решения жителя и не закрыт решением {ManualReviewId}.",
                    incident.Id,
                    payload.ManualReviewId);
                continue;
            }

            incident.CloseByAdminDecision(payload.DecidedAt, payload.DecisionReason);
            EnqueueIncidentClosed(envelope, incident, payload.DecidedBy, payload.DecidedAt);
        }
    }

    private void EnqueueIncidentClosed(
        EventEnvelope<ManualReviewDecisionRecordedV1> source,
        Incident incident,
        Guid decidedBy,
        DateTimeOffset decidedAt)
    {
        var payload = new IncidentClosedV1
        {
            IncidentId = incident.Id,
            CloseReason = IncidentCloseReason.AdminDecision.ToString(),
            ClosedBy = decidedBy,
            ClosedAt = decidedAt,
        };
        var envelope = EventEnvelope<IncidentClosedV1>.Create(
            payload,
            source.CorrelationId,
            decidedAt) with
        {
            ActorId = decidedBy,
            ActorRole = "CityAdmin",
        };

        outbox.Enqueue(envelope, AggregateTypes.Incident, incident.Id.ToString());
    }
}
