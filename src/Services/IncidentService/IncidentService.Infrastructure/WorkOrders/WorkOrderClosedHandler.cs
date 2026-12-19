using Contracts.Events;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Kafka;
using IncidentService.Domain.Incidents;
using IncidentService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IncidentService.Infrastructure.WorkOrders;

/// <summary>
/// Реакция на закрытие наряда: открывает окно подтверждения каждому связанному инциденту.
/// </summary>
/// <remarks>
/// Окно открывается только для <c>closeReason = Resolved</c>. Повторное событие и повторный
/// <c>incidentId</c> не создают новых окон. Если хотя бы один инцидент из события не найден,
/// обработчик завершается ошибкой целиком: частичный набор окон хуже повторной доставки.
/// </remarks>
/// <param name="dbContext">Контекст базы Incident.</param>
/// <param name="logger">Журнал обработчика.</param>
public sealed class WorkOrderClosedHandler(
    IncidentDbContext dbContext,
    ILogger<WorkOrderClosedHandler> logger) : IEventHandler<WorkOrderClosedV1>
{
    /// <inheritdoc />
    public async Task HandleAsync(EventEnvelope<WorkOrderClosedV1> envelope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        var payload = envelope.Payload;
        if (!string.Equals(payload.CloseReason, "Resolved", StringComparison.Ordinal))
        {
            return;
        }

        var incidentIds = payload.IncidentIds
            .Append(payload.IncidentId)
            .Distinct()
            .ToArray();

        var incidents = await dbContext.Incidents
            .Where(incident => incidentIds.Contains(incident.Id))
            .ToListAsync(cancellationToken);

        if (incidents.Count != incidentIds.Length)
        {
            var missing = incidentIds.Except(incidents.Select(incident => incident.Id));
            throw new InvalidOperationException(
                $"WorkOrderClosed {payload.WorkOrderId}: не найдены инциденты {string.Join(", ", missing)}.");
        }

        var incidentsWithOpenWindow = await dbContext.ComplaintWindows
            .Where(window => incidentIds.Contains(window.IncidentId)
                && window.Status == ComplaintWindowStatus.Open)
            .Select(window => window.IncidentId)
            .ToHashSetAsync(cancellationToken);

        var opened = 0;

        foreach (var incident in incidents)
        {
            var alreadyHandled = await dbContext.ComplaintWindows
                .AnyAsync(
                    window => window.IncidentId == incident.Id
                        && window.SourceWorkOrderId == payload.WorkOrderId,
                    cancellationToken);

            if (alreadyHandled || incident.Status is IncidentStatus.Closed or IncidentStatus.Cancelled)
            {
                continue;
            }

            if (incidentsWithOpenWindow.Contains(incident.Id))
            {
                throw new InvalidOperationException(
                    $"У инцидента {incident.Id} уже есть открытое окно подтверждения.");
            }

            dbContext.ComplaintWindows.Add(
                IncidentComplaintWindow.Open(incident.Id, payload.WorkOrderId, payload.ClosedAt));
            incident.MarkAwaitingResident(payload.ClosedAt);
            incidentsWithOpenWindow.Add(incident.Id);
            opened++;
        }

        if (opened > 0)
        {
            logger.LogInformation(
                "WorkOrderClosed {WorkOrderId}: открыто окон подтверждения — {WindowCount}.",
                payload.WorkOrderId,
                opened);
        }
    }
}
