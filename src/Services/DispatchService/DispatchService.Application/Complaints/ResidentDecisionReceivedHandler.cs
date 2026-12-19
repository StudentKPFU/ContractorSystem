using Contracts.Common;
using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Kafka;
using Contracts.Messaging.Outbox;
using DispatchService.Application.Incidents;
using DispatchService.Application.Persistence;
using DispatchService.Application.WorkOrders;
using DispatchService.Domain.Complaints;
using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DispatchService.Application.Complaints;

/// <summary>
/// Обрабатывает претензию жителя: сохраняет её и сразу создаёт наряд исходной организации.
/// </summary>
/// <remarks>
/// Транзакцией и коммитом владеет Kafka-потребитель. Если активный подходящий наряд уже есть,
/// новый не создаётся: спорный инцидент привязывается к нему как дубликат. Решение о дубликате
/// и создание наряда выполняются под той же категорийной блокировкой, что и N-13.
/// </remarks>
/// <param name="dbContext">Доступ к данным Dispatch.</param>
/// <param name="outbox">Запись события в Outbox текущей транзакции.</param>
/// <param name="duplicateResolver">Поиск активного дубликата.</param>
/// <param name="categoryLock">Блокировка категории на время решения.</param>
/// <param name="logger">Журнал.</param>
public sealed class ResidentDecisionReceivedHandler(
    IDispatchDbContext dbContext,
    IOutboxWriter outbox,
    IWorkOrderDuplicateResolver duplicateResolver,
    IWorkOrderCategoryLock categoryLock,
    ILogger<ResidentDecisionReceivedHandler> logger) : IEventHandler<ResidentDecisionReceivedV1>
{
    /// <inheritdoc />
    public async Task HandleAsync(EventEnvelope<ResidentDecisionReceivedV1> envelope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        var complaint = envelope.Payload;
        if (!string.Equals(complaint.Decision, "Rejected", StringComparison.Ordinal))
        {
            logger.LogWarning(
                "Событие {EventId} содержит неподдерживаемое решение жителя {Decision}; претензия не создана.",
                envelope.EventId,
                complaint.Decision);
            return;
        }

        var alreadyHandled = await dbContext.ResidentComplaints
            .AsNoTracking()
            .AnyAsync(
                item => item.SourceEventId == envelope.EventId
                    || (item.SourceWorkOrderId == complaint.SourceWorkOrderId
                        && item.IncidentId == complaint.IncidentId),
                cancellationToken);

        if (alreadyHandled)
        {
            logger.LogInformation(
                "Претензия по инциденту {IncidentId} и наряду {SourceWorkOrderId} уже обработана.",
                complaint.IncidentId,
                complaint.SourceWorkOrderId);
            return;
        }

        var source = await dbContext.WorkOrders
            .AsNoTracking()
            .Include(workOrder => workOrder.SlaIntervals)
            .SingleOrDefaultAsync(workOrder => workOrder.Id == complaint.SourceWorkOrderId, cancellationToken);

        if (source is null
            || source.Status != WorkOrderStatus.Closed
            || source.CloseReason != WorkOrderCloseReason.Resolved)
        {
            logger.LogWarning(
                "Претензия по инциденту {IncidentId} не обработана: наряд {SourceWorkOrderId} не найден или не закрыт как Resolved.",
                complaint.IncidentId,
                complaint.SourceWorkOrderId);
            return;
        }

        var incidentLink = await dbContext.WorkOrderIncidents
            .AsNoTracking()
            .SingleOrDefaultAsync(
                link => link.WorkOrderId == source.Id && link.IncidentId == complaint.IncidentId,
                cancellationToken);

        var slaInterval = source.SlaIntervals
            .OrderByDescending(interval => interval.IntervalIndex)
            .FirstOrDefault();

        if (incidentLink is null
            || slaInterval is null
            || source.ContractorId == Guid.Empty
            || string.IsNullOrWhiteSpace(source.CityCode))
        {
            logger.LogWarning(
                "Претензия по инциденту {IncidentId} не обработана: у наряда {SourceWorkOrderId} неполные данные для нового назначения.",
                complaint.IncidentId,
                complaint.SourceWorkOrderId);
            return;
        }

        await categoryLock.AcquireAsync(incidentLink.IncidentCategory, cancellationToken);
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();

        var duplicate = await duplicateResolver.ResolveAsync(
            new IncidentSnapshot(
                complaint.IncidentId,
                incidentLink.IncidentCategory,
                incidentLink.IncidentAssetId,
                incidentLink.IncidentLatitude,
                incidentLink.IncidentLongitude,
                incidentLink.IncidentRegisteredAt),
            referenceAt: now,
            cancellationToken: cancellationToken);

        var storedComplaint = ResidentComplaint.Create(
            complaint.SourceWorkOrderId,
            complaint.IncidentId,
            complaint.ResidentId,
            complaint.Comment,
            complaint.DecidedAt,
            now,
            envelope.EventId);
        dbContext.ResidentComplaints.Add(storedComplaint);

        var addressText = incidentLink.IncidentAddressText ?? source.AddressText;
        if (duplicate is not null)
        {
            var alreadyLinked = await dbContext.WorkOrderIncidents
                .AnyAsync(
                    link => link.WorkOrderId == duplicate.WorkOrderId
                        && link.IncidentId == complaint.IncidentId,
                    cancellationToken);

            if (!alreadyLinked)
            {
                dbContext.WorkOrderIncidents.Add(WorkOrderIncident.LinkDuplicate(
                    workOrderId: duplicate.WorkOrderId,
                    incidentId: complaint.IncidentId,
                    incidentCategory: incidentLink.IncidentCategory,
                    incidentLatitude: incidentLink.IncidentLatitude,
                    incidentLongitude: incidentLink.IncidentLongitude,
                    incidentAssetId: incidentLink.IncidentAssetId,
                    incidentRegisteredAt: incidentLink.IncidentRegisteredAt,
                    reason: duplicate.Reason,
                    now: now,
                    incidentAddressText: addressText));
            }

            logger.LogInformation(
                "Претензия по инциденту {IncidentId} привязана к активному наряду {WorkOrderId}: {Reason}.",
                complaint.IncidentId,
                duplicate.WorkOrderId,
                duplicate.Reason);
            return;
        }

        var slaPlan = RestoreSlaPlan(slaInterval);
        var workOrder = WorkOrder.Assign(
            primaryIncidentId: complaint.IncidentId,
            categoryCode: incidentLink.IncidentCategory,
            cityCode: source.CityCode!,
            assetId: incidentLink.IncidentAssetId,
            latitude: incidentLink.IncidentLatitude,
            longitude: incidentLink.IncidentLongitude,
            contractorId: source.ContractorId,
            projectionVersion: source.ProjectionVersion,
            slaPlan: slaPlan,
            triggerEventId: envelope.EventId,
            now: now,
            addressText: addressText,
            sourceComplaintId: storedComplaint.Id);

        dbContext.WorkOrders.Add(workOrder);
        dbContext.WorkOrderIncidents.Add(WorkOrderIncident.LinkPrimary(
            workOrderId: workOrder.Id,
            incidentId: complaint.IncidentId,
            incidentCategory: incidentLink.IncidentCategory,
            incidentLatitude: incidentLink.IncidentLatitude,
            incidentLongitude: incidentLink.IncidentLongitude,
            incidentAssetId: incidentLink.IncidentAssetId,
            incidentRegisteredAt: incidentLink.IncidentRegisteredAt,
            now: now,
            incidentAddressText: addressText));
        EnqueueAssignedEvent(envelope, workOrder, now);

        logger.LogInformation(
            "По претензии {ComplaintId} создан наряд {WorkOrderId} для организации {ContractorId}.",
            storedComplaint.Id,
            workOrder.Id,
            workOrder.ContractorId);
    }

    private static SlaPlan RestoreSlaPlan(SlaInterval interval)
    {
        var reactionMinutes = (int)Math.Round((interval.ReactionDeadline - interval.StartedAt).TotalMinutes);
        var resolutionMinutes = (int)Math.Round((interval.ResolutionDeadline - interval.StartedAt).TotalMinutes);

        return new SlaPlan(
            interval.SlaRuleId,
            interval.Priority,
            reactionMinutes,
            resolutionMinutes);
    }

    private void EnqueueAssignedEvent(
        EventEnvelope<ResidentDecisionReceivedV1> cause,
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
