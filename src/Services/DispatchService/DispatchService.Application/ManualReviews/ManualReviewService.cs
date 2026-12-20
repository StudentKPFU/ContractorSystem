using Contracts.Common;
using Contracts.Events;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Outbox;
using DispatchService.Application.Persistence;
using DispatchService.Application.Sla;
using DispatchService.Application.WorkOrders;
using DispatchService.Domain.Reviews;
using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Application.ManualReviews;

/// <summary>Принимает решения мэрии по ручным разборам.</summary>
/// <param name="dbContext">Доступ к данным Dispatch.</param>
/// <param name="outbox">Запись событий в Outbox текущей транзакции.</param>
/// <param name="categoryLock">Блокировка категории, общая с N-13 и закрытием наряда.</param>
/// <param name="slaRules">Подбор норматива для наряда без прежнего SLA.</param>
public sealed class ManualReviewService(
    IDispatchDbContext dbContext,
    IOutboxWriter outbox,
    IWorkOrderCategoryLock categoryLock,
    ISlaRuleResolver slaRules,
    IManualReviewContractorDirectory contractorDirectory)
{
    private const int MaxReasonLength = 2000;

    /// <summary>Применяет решение мэрии и фиксирует его в той же транзакции.</summary>
    /// <param name="request">Команда решения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Компактный результат решения.</returns>
    public async Task<ManualReviewDecisionResult> DecideAsync(
        DecideManualReviewCommand request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);

        var workOrderId = await dbContext.ManualReviews
            .AsNoTracking()
            .Where(review => review.Id == request.ManualReviewId)
            .Select(review => (Guid?)review.WorkOrderId)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new ManualReviewNotFoundException(request.ManualReviewId);
        var categoryCode = await dbContext.WorkOrders
            .AsNoTracking()
            .Where(workOrder => workOrder.Id == workOrderId)
            .Select(workOrder => workOrder.CategoryCode)
            .SingleAsync(cancellationToken);

        // Связи инцидентов и закрытие наряда меняются в N-13 и W-10 под этим же ключом.
        await categoryLock.AcquireAsync(categoryCode, cancellationToken);

        var review = await dbContext.ManualReviews
            .SingleAsync(item => item.Id == request.ManualReviewId, cancellationToken);
        if (review.Status == ManualReviewStatus.Decided)
        {
            if (review.Decision == request.Decision)
            {
                return MapResult(review);
            }

            throw new ManualReviewStateConflictException(
                "По ручному разбору уже принято другое решение.");
        }

        if (review.Status != ManualReviewStatus.Open)
        {
            throw new ManualReviewStateConflictException(
                $"Разбор в состоянии {review.Status} нельзя решить.");
        }

        var workOrder = await dbContext.WorkOrders
            .Include(item => item.SlaIntervals)
            .SingleAsync(item => item.Id == review.WorkOrderId, cancellationToken);
        if (workOrder.Status != WorkOrderStatus.ManualReview)
        {
            throw new ManualReviewStateConflictException(
                $"Наряд {workOrder.Id} уже не находится в ручном разборе.");
        }

        var reason = NormalizeReason(request.Reason);
        if (!ManualReview.AllowedDecisions(review.Kind).Contains(request.Decision))
        {
            throw new ManualReviewValidationException(
                $"Решение {request.Decision} недопустимо для разбора вида {review.Kind}.");
        }

        ValidateDecisionFields(request);
        var links = await dbContext.WorkOrderIncidents
            .AsNoTracking()
            .Where(link => link.WorkOrderId == workOrder.Id)
            .ToListAsync(cancellationToken);
        var incidentIds = BuildIncidentIds(workOrder.PrimaryIncidentId, links);
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        var decisionEventId = Guid.CreateVersion7();
        Guid? newContractorId = null;
        Guid? resultWorkOrderId = null;
        WorkOrder? newWorkOrder = null;
        SlaPlan? nextPlan = null;

        if (request.Decision is ManualReviewDecision.Rework or ManualReviewDecision.ReassignContractor)
        {
            var lastInterval = workOrder.SlaIntervals
                .OrderByDescending(interval => interval.IntervalIndex)
                .FirstOrDefault();
            nextPlan = lastInterval?.RestorePlan();
        }

        if (request.Decision == ManualReviewDecision.ReassignContractor)
        {
            var organization = await LoadEligibleOrganizationAsync(request.NewContractorId, cancellationToken);
            if (workOrder.ContractorId != Guid.Empty && workOrder.ContractorId == organization.Id)
            {
                throw new ManualReviewValidationException(
                    "При переназначении нужно выбрать другую организацию.");
            }

            var cityCode = workOrder.CityCode ?? organization.CityCode;
            if (nextPlan is null)
            {
                var sla = await slaRules.ResolveAsync(categoryCode, cityCode, cancellationToken);
                if (!sla.IsResolved)
                {
                    throw new ManualReviewStateConflictException(
                        $"Не удалось подобрать SLA для новой организации: {sla.Reason}");
                }

                nextPlan = new SlaPlan(
                    sla.SlaRuleId,
                    sla.Priority,
                    sla.ReactionMinutes,
                    sla.ResolutionMinutes);
            }

            newWorkOrder = CreateReplacementWorkOrder(
                workOrder,
                organization.Id,
                cityCode,
                nextPlan,
                links,
                decisionEventId,
                now);
            newContractorId = organization.Id;
            resultWorkOrderId = newWorkOrder.Id;
            workOrder.Close(WorkOrderCloseReason.Reassigned, now);
            dbContext.WorkOrders.Add(newWorkOrder);
        }
        else if (request.Decision == ManualReviewDecision.Rework)
        {
            if (nextPlan is null)
            {
                throw new ManualReviewStateConflictException(
                    $"У наряда {workOrder.Id} нет интервала SLA для нового цикла.");
            }

            var interval = workOrder.ReturnToWorkAfterManualReview(nextPlan, decisionEventId, now);
            dbContext.SlaIntervals.Add(interval);
            resultWorkOrderId = workOrder.Id;
        }
        else
        {
            workOrder.Close(WorkOrderCloseReason.Cancelled, now);
        }

        review.Decide(
            request.Decision,
            reason,
            newContractorId,
            resultWorkOrderId,
            request.ActorId,
            now);

        var decisionEnvelope = EventEnvelope<ManualReviewDecisionRecordedV1>.Create(
                new ManualReviewDecisionRecordedV1
                {
                    ManualReviewId = review.Id,
                    WorkOrderId = workOrder.Id,
                    IncidentIds = incidentIds,
                    Kind = review.Kind.ToString(),
                    Decision = review.Decision!.Value.ToString(),
                    DecisionReason = review.DecisionReason!,
                    NewContractorId = review.NewContractorId,
                    ResultWorkOrderId = review.ResultWorkOrderId,
                    DecidedBy = request.ActorId,
                    DecidedAt = review.DecidedAt!.Value,
                },
                request.CorrelationId,
                now)
            with
        {
            EventId = decisionEventId,
            ActorId = request.ActorId,
            ActorRole = "CityAdmin",
            TenantId = workOrder.ContractorId,
        };
        outbox.Enqueue(decisionEnvelope, AggregateTypes.WorkOrder, workOrder.Id.ToString());

        if (request.Decision != ManualReviewDecision.Rework)
        {
            EnqueueClosed(request, workOrder, incidentIds, now);
        }

        if (newWorkOrder is not null)
        {
            EnqueueAssigned(request, newWorkOrder, decisionEnvelope.EventId, now);
        }
        else if (request.Decision == ManualReviewDecision.Rework)
        {
            EnqueueAssigned(request, workOrder, decisionEnvelope.EventId, now);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ManualReviewStateConflictException(
                "Состояние наряда или разбора изменилось во время принятия решения.");
        }
        await transaction.CommitAsync(cancellationToken);
        return MapResult(review);
    }

    private async Task<EligibleContractor> LoadEligibleOrganizationAsync(
        Guid? contractorId,
        CancellationToken cancellationToken)
    {
        if (contractorId is null || contractorId == Guid.Empty)
        {
            throw new ManualReviewValidationException("Для переназначения нужна новая организация.");
        }

        return await contractorDirectory.FindEligibleAsync(contractorId.Value, cancellationToken)
            ?? throw new ManualReviewValidationException(
                "Организация не найдена или не может получать наряды.");
    }

    private static void ValidateDecisionFields(DecideManualReviewCommand request)
    {
        if (request.Decision == ManualReviewDecision.ReassignContractor)
        {
            if (request.NewContractorId is null || request.NewContractorId == Guid.Empty)
            {
                throw new ManualReviewValidationException("Для переназначения нужна новая организация.");
            }
        }
        else if (request.NewContractorId is not null)
        {
            throw new ManualReviewValidationException(
                "Новая организация допустима только при переназначении.");
        }
    }

    private static string NormalizeReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ManualReviewValidationException("Обоснование решения обязательно.");
        }

        var normalized = reason.Trim();
        if (normalized.Length > MaxReasonLength)
        {
            throw new ManualReviewValidationException(
                $"Обоснование не должно превышать {MaxReasonLength} символов.");
        }

        return normalized;
    }

    private static IReadOnlyList<Guid> BuildIncidentIds(
        Guid primaryIncidentId,
        IReadOnlyCollection<WorkOrderIncident> links)
        =>
        [
            primaryIncidentId,
            .. links
                .Select(link => link.IncidentId)
                .Where(id => id != primaryIncidentId)
                .Distinct()
                .OrderBy(id => id),
        ];

    private WorkOrder CreateReplacementWorkOrder(
        WorkOrder source,
        Guid contractorId,
        string cityCode,
        SlaPlan plan,
        IReadOnlyCollection<WorkOrderIncident> links,
        Guid decisionEventId,
        DateTimeOffset now)
    {
        var replacement = WorkOrder.Assign(
            primaryIncidentId: source.PrimaryIncidentId,
            categoryCode: source.CategoryCode,
            cityCode: cityCode,
            assetId: source.AssetId,
            latitude: source.Latitude,
            longitude: source.Longitude,
            contractorId: contractorId,
            projectionVersion: source.ProjectionVersion,
            slaPlan: plan,
            triggerEventId: decisionEventId,
            now: now,
            addressText: source.AddressText,
            sourceComplaintId: source.SourceComplaintId);

        foreach (var link in links.OrderBy(item => item.IncidentId))
        {
            if (link.IncidentId == source.PrimaryIncidentId)
            {
                dbContext.WorkOrderIncidents.Add(WorkOrderIncident.LinkPrimary(
                    replacement.Id,
                    link.IncidentId,
                    link.IncidentCategory,
                    link.IncidentLatitude,
                    link.IncidentLongitude,
                    link.IncidentAssetId,
                    link.IncidentRegisteredAt,
                    now,
                    link.IncidentAddressText));
            }
            else
            {
                dbContext.WorkOrderIncidents.Add(WorkOrderIncident.LinkDuplicate(
                    replacement.Id,
                    link.IncidentId,
                    link.IncidentCategory,
                    link.IncidentLatitude,
                    link.IncidentLongitude,
                    link.IncidentAssetId,
                    link.IncidentRegisteredAt,
                    "Перенесено при переназначении",
                    now,
                    link.IncidentAddressText));
            }
        }

        return replacement;
    }

    private void EnqueueClosed(
        DecideManualReviewCommand request,
        WorkOrder workOrder,
        IReadOnlyList<Guid> incidentIds,
        DateTimeOffset now)
    {
        var closed = EventEnvelope<WorkOrderClosedV1>.Create(
                new WorkOrderClosedV1
                {
                    WorkOrderId = workOrder.Id,
                    IncidentId = workOrder.PrimaryIncidentId,
                    IncidentIds = incidentIds,
                    ClosedAt = now,
                    ClosedBy = request.ActorId,
                    CloseReason = workOrder.CloseReason!.Value.ToString(),
                    AttachmentIds = [],
                },
                request.CorrelationId,
                now)
            with
        {
            ActorId = request.ActorId,
            ActorRole = "CityAdmin",
            TenantId = workOrder.ContractorId,
        };
        outbox.Enqueue(closed, AggregateTypes.WorkOrder, workOrder.Id.ToString());
    }

    private void EnqueueAssigned(
        DecideManualReviewCommand request,
        WorkOrder workOrder,
        Guid causationId,
        DateTimeOffset now)
    {
        var interval = workOrder.ActiveSlaInterval
            ?? throw new InvalidOperationException(
                $"У наряда {workOrder.Id} нет активного интервала SLA.");
        var assigned = EventEnvelope<WorkOrderAssignedV1>.Create(
                new WorkOrderAssignedV1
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
                },
                request.CorrelationId,
                now)
            with
        {
            CausationId = causationId,
            ActorId = request.ActorId,
            ActorRole = "CityAdmin",
            TenantId = workOrder.ContractorId,
        };
        outbox.Enqueue(assigned, AggregateTypes.WorkOrder, workOrder.Id.ToString());
    }

    private static ManualReviewDecisionResult MapResult(ManualReview review)
        => new(
            review.Id,
            review.Status.ToString(),
            review.Decision!.Value.ToString(),
            review.ResultWorkOrderId,
            review.DecidedAt!.Value);

}
