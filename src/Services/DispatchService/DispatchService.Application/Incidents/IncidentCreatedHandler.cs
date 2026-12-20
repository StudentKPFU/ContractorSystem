using Contracts.Common;
using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Kafka;
using Contracts.Messaging.Outbox;
using DispatchService.Application.Routing;
using DispatchService.Application.Sla;
using DispatchService.Application.Persistence;
using DispatchService.Application.WorkOrders;
using DispatchService.Domain.WorkOrders;
using DispatchService.Domain.Reviews;
using Microsoft.Extensions.Logging;

namespace DispatchService.Application.Incidents;

/// <summary>
/// Обрабатывает <c>IncidentCreated</c>: привязывает дубликат к активному наряду либо создаёт
/// новый наряд и публикует <c>WorkOrderAssigned</c> в той же транзакции.
/// </summary>
/// <remarks>
/// Транзакцией и коммитом владеет фоновый потребитель: обработчик только меняет состояние
/// через <see cref="IDispatchDbContext"/> и не вызывает <c>SaveChanges</c>. Inbox защищает от
/// повтора того же события, а <see cref="IWorkOrderDuplicateResolver"/> — от нового наряда
/// для уже известного происшествия. Поиск и привязка выполняются под блокировкой категории,
/// общей с закрытием наряда.
/// </remarks>
/// <param name="dbContext">Доступ к данным Dispatch.</param>
/// <param name="outbox">Запись события в Outbox текущей транзакции.</param>
/// <param name="routing">Подбор ответственной организации и версии проекции.</param>
/// <param name="slaRules">Подбор норматива SLA для нового наряда.</param>
/// <param name="duplicateResolver">Определение дубликата среди существующих нарядов.</param>
/// <param name="categoryLock">Блокировка категории на время решения и привязки.</param>
/// <param name="logger">Логгер.</param>
public sealed class IncidentCreatedHandler(
    IDispatchDbContext dbContext,
    IOutboxWriter outbox,
    IIncidentRoutingService routing,
    ISlaRuleResolver slaRules,
    IWorkOrderDuplicateResolver duplicateResolver,
    IWorkOrderCategoryLock categoryLock,
    ILogger<IncidentCreatedHandler> logger) : IEventHandler<IncidentCreatedV1>
{
    /// <inheritdoc />
    public async Task HandleAsync(EventEnvelope<IncidentCreatedV1> envelope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        var incident = envelope.Payload;

        await categoryLock.AcquireAsync(incident.CategoryCode, cancellationToken);

        var duplicate = await duplicateResolver.ResolveAsync(
            new IncidentSnapshot(
                incident.IncidentId,
                incident.CategoryCode,
                incident.AssetId,
                incident.Latitude,
                incident.Longitude,
                incident.RegisteredAt),
            incident.RegisteredAt,
            cancellationToken);

        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();

        if (duplicate is not null)
        {
            var duplicateLink = WorkOrderIncident.LinkDuplicate(
                workOrderId: duplicate.WorkOrderId,
                incidentId: incident.IncidentId,
                incidentCategory: incident.CategoryCode,
                incidentLatitude: incident.Latitude,
                incidentLongitude: incident.Longitude,
                incidentAssetId: incident.AssetId,
                incidentRegisteredAt: incident.RegisteredAt,
                reason: duplicate.Reason,
                now: now,
                incidentAddressText: incident.AddressText);

            dbContext.WorkOrderIncidents.Add(duplicateLink);

            logger.LogInformation(
                "Инцидент {IncidentId} привязан как дубликат к наряду {WorkOrderId}: {Reason}.",
                incident.IncidentId,
                duplicate.WorkOrderId,
                duplicate.Reason);
            return;
        }

        var decision = await routing.RouteAsync(
            incident.CategoryCode,
            incident.AssetKindCode,
            incident.Latitude,
            incident.Longitude,
            cancellationToken);

        var sla = decision.IsRouted && !string.IsNullOrWhiteSpace(decision.CityCode)
            ? await slaRules.ResolveAsync(incident.CategoryCode, decision.CityCode, cancellationToken)
            : SlaRuleResolution.Unresolved(
                decision.IsRouted
                    ? "Маршрутизация не определила город объекта."
                    : decision.Reason);

        var canAssign = decision.IsRouted && sla.IsResolved;
        var manualReviewReason = canAssign
            ? null
            : decision.IsRouted
                ? $"SLA не запущен: {sla.Reason}"
                : decision.Reason;

        var workOrder = canAssign
            ? WorkOrder.Assign(
                primaryIncidentId: incident.IncidentId,
                categoryCode: incident.CategoryCode,
                cityCode: decision.CityCode!,
                assetId: incident.AssetId,
                latitude: incident.Latitude,
                longitude: incident.Longitude,
                contractorId: decision.ContractorId!.Value,
                projectionVersion: decision.ProjectionVersion,
                slaPlan: new SlaPlan(
                    sla.SlaRuleId,
                    sla.Priority,
                    sla.ReactionMinutes,
                    sla.ResolutionMinutes),
                triggerEventId: envelope.EventId,
                now: now,
                addressText: incident.AddressText,
                routedFacilityId: decision.FacilityId)
            : WorkOrder.CreateForManualReview(
                primaryIncidentId: incident.IncidentId,
                categoryCode: incident.CategoryCode,
                cityCode: decision.CityCode,
                assetId: incident.AssetId,
                latitude: incident.Latitude,
                longitude: incident.Longitude,
                projectionVersion: decision.ProjectionVersion,
                reason: manualReviewReason ?? decision.Reason,
                now: now,
                addressText: incident.AddressText,
                routedFacilityId: decision.FacilityId);

        var link = WorkOrderIncident.LinkPrimary(
            workOrderId: workOrder.Id,
            incidentId: incident.IncidentId,
            incidentCategory: incident.CategoryCode,
            incidentLatitude: incident.Latitude,
            incidentLongitude: incident.Longitude,
            incidentAssetId: incident.AssetId,
            incidentRegisteredAt: incident.RegisteredAt,
            now: now,
            incidentAddressText: incident.AddressText);

        dbContext.WorkOrders.Add(workOrder);
        dbContext.WorkOrderIncidents.Add(link);

        if (canAssign)
        {
            EnqueueAssignedEvent(envelope, workOrder, now);

            logger.LogInformation(
                "Инцидент {IncidentId} назначен наряду {WorkOrderId} организации {ContractorId}; запущен SLA {SlaRuleId}.",
                incident.IncidentId,
                workOrder.Id,
                decision.ContractorId,
                sla.SlaRuleId);
        }
        else
        {
            var manualReview = ManualReview.Open(
                workOrderId: workOrder.Id,
                incidentId: incident.IncidentId,
                kind: ManualReviewKind.Other,
                reason: manualReviewReason ?? decision.Reason,
                residentComment: null,
                now: now);
            dbContext.ManualReviews.Add(manualReview);

            var opened = EventEnvelope<ManualReviewOpenedV1>.Create(
                    new ManualReviewOpenedV1
                    {
                        ManualReviewId = manualReview.Id,
                        WorkOrderId = workOrder.Id,
                        IncidentId = incident.IncidentId,
                        Kind = manualReview.Kind.ToString(),
                        Reason = manualReview.Reason,
                        CreatedAt = manualReview.CreatedAt,
                    },
                    envelope.CorrelationId,
                    now)
                with
            {
                CausationId = envelope.EventId,
            };
            outbox.Enqueue(opened, AggregateTypes.WorkOrder, workOrder.Id.ToString());

            logger.LogWarning(
                "Инцидент {IncidentId} отправлен на ручной разбор: {Reason}.",
                incident.IncidentId,
                manualReviewReason);
        }
    }

    /// <summary>
    /// Ставит в Outbox событие <c>WorkOrderAssigned</c> в транзакции обработки <c>IncidentCreated</c>.
    /// </summary>
    /// <remarks>
    /// Событие содержит снимок запущенного интервала SLA. Корреляция продолжает цепочку
    /// входящего события, причина — его <c>eventId</c>.
    /// </remarks>
    private void EnqueueAssignedEvent(
        EventEnvelope<IncidentCreatedV1> cause,
        WorkOrder workOrder,
        DateTimeOffset now)
    {
        var interval = workOrder.ActiveSlaInterval
            ?? throw new InvalidOperationException(
                $"У назначенного наряда {workOrder.Id} отсутствует активный интервал SLA.");

        var payload = new WorkOrderAssignedV1
        {
            WorkOrderId = workOrder.Id,
            IncidentId = workOrder.PrimaryIncidentId,
            PrimaryIncidentId = workOrder.PrimaryIncidentId,
            CategoryCode = workOrder.CategoryCode,
            AssetId = workOrder.AssetId,
            Latitude = workOrder.Latitude,
            Longitude = workOrder.Longitude,
            ContractorId = workOrder.ContractorId,
            ProjectionVersion = workOrder.ProjectionVersion,
            AssignedAt = workOrder.AssignedAt,
            SlaInterval = new WorkOrderSlaIntervalV1
            {
                IntervalIndex = interval.IntervalIndex,
                SlaRuleId = interval.SlaRuleId,
                ReactionDeadline = interval.ReactionDeadline,
                ResolutionDeadline = interval.ResolutionDeadline,
            },
        };

        var assigned = EventEnvelope<WorkOrderAssignedV1>.Create(payload, cause.CorrelationId, now) with
        {
            CausationId = cause.EventId,
        };

        outbox.Enqueue(assigned, AggregateTypes.WorkOrder, workOrder.Id.ToString());
    }

}
