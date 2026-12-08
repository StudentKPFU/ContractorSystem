using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Kafka;
using Contracts.Messaging.Outbox;
using DispatchService.Application.Routing;
using DispatchService.Application.Persistence;
using DispatchService.Domain.WorkOrders;
using Microsoft.Extensions.Logging;

namespace DispatchService.Application.Incidents;

/// <summary>
/// Обрабатывает <c>IncidentCreated</c>: создаёт наряд, связывает его с инцидентом и публикует
/// <c>WorkOrderAssigned</c> в той же транзакции.
/// </summary>
/// <remarks>
/// Транзакцией и коммитом владеет фоновый потребитель: обработчик только меняет состояние
/// через <see cref="IDispatchDbContext"/> и не вызывает <c>SaveChanges</c>. Дедупликацию
/// выполняет Inbox потребителя, поэтому повторная доставка не создаёт второй наряд.
/// STUB-16: определение дубликатов инцидентов не реализовано (N-13) — каждое событие создаёт наряд.
/// </remarks>
/// <param name="dbContext">Доступ к данным Dispatch.</param>
/// <param name="outbox">Запись события в Outbox текущей транзакции.</param>
/// <param name="options">Настройки с организацией-заглушкой и версией проекции.</param>
/// <param name="logger">Логгер.</param>
public sealed class IncidentCreatedHandler(
    IDispatchDbContext dbContext,
    IOutboxWriter outbox,
    IIncidentRoutingService routing,
    ILogger<IncidentCreatedHandler> logger) : IEventHandler<IncidentCreatedV1>
{
    /// <inheritdoc />
    public async Task HandleAsync(EventEnvelope<IncidentCreatedV1> envelope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        var incident = envelope.Payload;
        var now = TruncateToMicroseconds(DateTimeOffset.UtcNow);

        var decision = await routing.RouteAsync(
            incident.CategoryCode,
            incident.AssetKindCode,
            incident.Latitude,
            incident.Longitude,
            cancellationToken);

        var workOrder = decision.IsRouted
            ? WorkOrder.Assign(
                primaryIncidentId: incident.IncidentId,
                categoryCode: incident.CategoryCode,
                assetId: incident.AssetId,
                latitude: incident.Latitude,
                longitude: incident.Longitude,
                contractorId: decision.ContractorId!.Value,
                projectionVersion: decision.ProjectionVersion,
                now: now)
            : WorkOrder.CreateForManualReview(
                primaryIncidentId: incident.IncidentId,
                categoryCode: incident.CategoryCode,
                assetId: incident.AssetId,
                latitude: incident.Latitude,
                longitude: incident.Longitude,
                projectionVersion: decision.ProjectionVersion,
                now: now);

        var link = WorkOrderIncident.LinkPrimary(
            workOrderId: workOrder.Id,
            incidentId: incident.IncidentId,
            incidentCategory: incident.CategoryCode,
            incidentLatitude: incident.Latitude,
            incidentLongitude: incident.Longitude,
            incidentAssetId: incident.AssetId,
            incidentRegisteredAt: incident.RegisteredAt,
            now: now);

        dbContext.WorkOrders.Add(workOrder);
        dbContext.WorkOrderIncidents.Add(link);

        if (decision.IsRouted)
        {
            EnqueueAssignedEvent(envelope, workOrder, now);

            logger.LogInformation(
                "Инцидент {IncidentId} назначен наряду {WorkOrderId} организации {ContractorId}.",
                incident.IncidentId,
                workOrder.Id,
                decision.ContractorId);
        }
        else
        {
            logger.LogInformation(
                "Инцидент {IncidentId} отправлен на ручной разбор: {Reason}.",
                incident.IncidentId,
                decision.Reason);
        }
    }

    /// <summary>
    /// Ставит в Outbox событие <c>WorkOrderAssigned</c> в транзакции обработки <c>IncidentCreated</c>.
    /// </summary>
    /// <remarks>
    /// STUB-21: интервал SLA не передаётся — в схеме поля необязательное, а сам интервал появится
    /// в L-01. Корреляция продолжает цепочку входящего события, причина — его <c>eventId</c>.
    /// </remarks>
    private void EnqueueAssignedEvent(
        EventEnvelope<IncidentCreatedV1> cause,
        WorkOrder workOrder,
        DateTimeOffset now)
    {
        var payload = new WorkOrderAssignedV1
        {
            WorkOrderId = workOrder.Id,
            IncidentId = workOrder.PrimaryIncidentId,
            CategoryCode = workOrder.CategoryCode,
            AssetId = workOrder.AssetId,
            Latitude = workOrder.Latitude,
            Longitude = workOrder.Longitude,
            ContractorId = workOrder.ContractorId,
            ProjectionVersion = workOrder.ProjectionVersion,
            AssignedAt = workOrder.AssignedAt,
        };

        var assigned = EventEnvelope<WorkOrderAssignedV1>.Create(payload, cause.CorrelationId, now) with
        {
            CausationId = cause.EventId,
        };

        outbox.Enqueue(assigned, AggregateTypes.WorkOrder, workOrder.Id.ToString());
    }

    /// <summary>
    /// Обрезает время до микросекунд: PostgreSQL хранит <c>timestamptz</c> с точностью до
    /// микросекунды, и без обрезки значение из БД отличается от значения в памяти на тики.
    /// </summary>
    private static DateTimeOffset TruncateToMicroseconds(DateTimeOffset value)
        => new(value.Ticks - (value.Ticks % 10), value.Offset);
}
