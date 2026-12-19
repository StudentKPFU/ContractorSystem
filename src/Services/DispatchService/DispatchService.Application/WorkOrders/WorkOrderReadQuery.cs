using System.Linq.Expressions;
using Contracts.Common;
using DispatchService.Application.Persistence;
using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Application.WorkOrders;

/// <summary>
/// Строит ролевые списки и карточку наряда поверх локальной схемы Dispatch.
/// </summary>
/// <param name="dbContext">Доступ к данным Dispatch.</param>
/// <param name="displayQuery">Отображаемые имена из проекций NSI.</param>
public sealed class WorkOrderReadQuery(
    IDispatchDbContext dbContext,
    IWorkOrderDisplayQuery displayQuery) : IWorkOrderReadQuery
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;
    private const int MaxSearchLength = 200;

    /// <inheritdoc />
    public async Task<PagedResult<WorkOrderListItem>> GetDispatcherListAsync(
        WorkOrderListFilter filter,
        WorkOrderActor actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(actor);

        var (page, pageSize, scope) = Validate(filter, actor);
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        var query = BuildQuery(filter, actor, scope, now);
        var (Items, TotalCount, TotalPages) = await LoadPageAsync(query, filter, scope, actor, page, pageSize, cancellationToken);
        var items = Items.Select(row => MapListItem(row, now)).ToList();
        await FillDisplayNamesAsync(Items, items, cancellationToken);

        return new PagedResult<WorkOrderListItem>(
            items,
            page,
            pageSize,
            TotalCount,
            TotalPages);
    }

    /// <inheritdoc />
    public async Task<PagedResult<MyWorkOrderListItem>> GetWorkerListAsync(
        WorkOrderListFilter filter,
        WorkOrderActor actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(actor);

        var (page, pageSize, scope) = Validate(filter, actor);
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        var query = BuildQuery(filter, actor, scope, now);
        var (Items, TotalCount, TotalPages) = await LoadPageAsync(query, filter, scope, actor, page, pageSize, cancellationToken);
        var items = Items.Select(row => MapWorkerItem(row, now)).ToList();

        return new PagedResult<MyWorkOrderListItem>(
            items,
            page,
            pageSize,
            TotalCount,
            TotalPages);
    }

    /// <inheritdoc />
    public async Task<PagedResult<WorkOrderListItem>> GetCityAdminListAsync(
        WorkOrderListFilter filter,
        WorkOrderActor actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(actor);

        var (page, pageSize, scope) = Validate(filter, actor);
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();
        var query = BuildQuery(filter, actor, scope, now);
        var (Items, TotalCount, TotalPages) = await LoadPageAsync(query, filter, scope, actor, page, pageSize, cancellationToken);
        var items = Items.Select(row => MapListItem(row, now)).ToList();
        await FillDisplayNamesAsync(Items, items, cancellationToken);

        return new PagedResult<WorkOrderListItem>(
            items,
            page,
            pageSize,
            TotalCount,
            TotalPages);
    }

    /// <inheritdoc />
    public async Task<WorkOrderView> GetCardAsync(
        Guid workOrderId,
        WorkOrderActor actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);

        var workOrder = await dbContext.WorkOrders
            .AsNoTracking()
            .Include(item => item.SlaIntervals)
            .Include(item => item.Assignments)
                .ThenInclude(assignment => assignment.Workers)
            .Include(item => item.Completions)
                .ThenInclude(completion => completion.Attachments)
            .SingleOrDefaultAsync(item => item.Id == workOrderId, cancellationToken)
            ?? throw new WorkOrderNotFoundException(workOrderId);

        EnsureCardAccess(workOrder, actor);

        var view = WorkOrderViewMapper.Map(workOrder);
        var assignments = view.Assignments ?? [];
        var completions = view.Completions ?? [];
        var workerIds = assignments
            .SelectMany(assignment => assignment.Workers)
            .Select(worker => worker.WorkerId)
            .Concat(completions.SelectMany(completion =>
                new[]
                {
                    completion.SubmittedBy,
                    completion.LeadWorkerId ?? Guid.Empty,
                    completion.ReviewedBy ?? Guid.Empty,
                }.Where(id => id != Guid.Empty)))
            .Distinct()
            .ToArray();
        var workerNames = await displayQuery.GetWorkerNamesAsync(workerIds, cancellationToken);
        var teamIds = assignments
            .Where(assignment => assignment.TeamId is not null)
            .Select(assignment => assignment.TeamId!.Value)
            .Distinct()
            .ToArray();
        var teamNames = teamIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await displayQuery.GetTeamNamesAsync(teamIds, cancellationToken);
        var organizationNames = await displayQuery.GetOrganizationNamesAsync(
            [workOrder.ContractorId],
            cancellationToken);
        ResidentComplaintView? complaint = null;
        if (workOrder.SourceComplaintId is { } complaintId)
        {
            complaint = await dbContext.ResidentComplaints
                .AsNoTracking()
                .Where(item => item.Id == complaintId)
                .Select(item => new ResidentComplaintView(
                    item.Id,
                    item.SourceWorkOrderId,
                    item.Comment,
                    item.DecidedAt))
                .SingleOrDefaultAsync(cancellationToken);
        }

        WorkOrderAssignmentView EnrichAssignment(WorkOrderAssignmentView assignment)
            => assignment with
            {
                TeamName = assignment.TeamId is { } assignmentTeamId
                    ? teamNames.GetValueOrDefault(assignmentTeamId)
                    : null,
                Workers =
                [
                    .. assignment.Workers.Select(worker => worker with
                    {
                        DisplayName = workerNames.GetValueOrDefault(worker.WorkerId),
                    }),
                ],
            };

        var enrichedAssignments = assignments.Select(EnrichAssignment).ToArray();
        var enrichedCompletions = completions
            .Select(completion => completion with
            {
                SubmittedByName = NameOrNull(workerNames, completion.SubmittedBy),
                LeadWorkerName = completion.LeadWorkerId is { } leadWorkerId
                    ? NameOrNull(workerNames, leadWorkerId)
                    : null,
                ReviewedByName = completion.ReviewedBy is { } reviewedBy
                    ? NameOrNull(workerNames, reviewedBy)
                    : null,
            })
            .ToArray();

        return view with
        {
            ContractorName = organizationNames.GetValueOrDefault(workOrder.ContractorId),
            Complaint = complaint,
            Assignment = view.Assignment is null
                ? null
                : enrichedAssignments.FirstOrDefault(assignment => assignment.Id == view.Assignment.Id)
                    ?? EnrichAssignment(view.Assignment),
            Assignments = enrichedAssignments,
            Completions = enrichedCompletions,
        };
    }

    /// <inheritdoc />
    public async Task<WorkOrderSummary> GetDispatcherSummaryAsync(
        WorkOrderActor actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (actor.Role != WorkOrderActorRole.Dispatcher)
        {
            throw new WorkOrderValidationException("Счётчики очереди доступны только Dispatcher.");
        }

        if (actor.OrganizationId is not { } organizationId)
        {
            throw new WorkOrderValidationException("Организация сотрудника не определена.");
        }

        var counts = await dbContext.WorkOrders
            .AsNoTracking()
            .Where(workOrder => workOrder.ContractorId == organizationId)
            .GroupBy(workOrder => workOrder.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        var acceptance = counts
            .Where(item => item.Status == WorkOrderStatus.Assigned)
            .Sum(item => item.Count);
        var history = counts
            .Where(item => item.Status == WorkOrderStatus.Closed)
            .Sum(item => item.Count);
        var all = counts.Sum(item => item.Count);

        return new WorkOrderSummary(
            Active: all - history,
            Acceptance: acceptance,
            History: history,
            All: all);
    }

    private static (int Page, int PageSize, WorkOrderListScope Scope) Validate(
        WorkOrderListFilter filter,
        WorkOrderActor actor)
    {
        var page = filter.Page ?? 1;
        var pageSize = filter.PageSize ?? DefaultPageSize;

        if (page < 1)
        {
            throw new WorkOrderValidationException("Номер страницы должен быть положительным.");
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            throw new WorkOrderValidationException(
                $"Размер страницы должен быть от 1 до {MaxPageSize}.");
        }

        if (filter.CreatedFrom > filter.CreatedTo)
        {
            throw new WorkOrderValidationException(
                "Начало диапазона создания не может быть позже конца.");
        }

        if (filter.Search is { Length: > MaxSearchLength })
        {
            throw new WorkOrderValidationException(
                $"Строка поиска не должна превышать {MaxSearchLength} символов.");
        }

        if (actor.Role != WorkOrderActorRole.CityAdmin && actor.OrganizationId is null)
        {
            throw new WorkOrderValidationException("Организация сотрудника не определена.");
        }

        var scope = filter.Scope ?? WorkOrderListScope.Active;
        switch (actor.Role)
        {
            case WorkOrderActorRole.Dispatcher:
                if (filter.ContractorId is not null)
                {
                    throw new WorkOrderValidationException(
                        "Фильтр по организации доступен только CityAdmin.");
                }

                break;
            case WorkOrderActorRole.Worker:
                if (scope is not (WorkOrderListScope.Active or WorkOrderListScope.History))
                {
                    throw new WorkOrderValidationException(
                        "Для исполнителя доступны только active и history.");
                }

                if (filter.AssignmentState is not null
                    || filter.WorkerId is not null
                    || filter.TeamId is not null
                    || filter.ContractorId is not null)
                {
                    throw new WorkOrderValidationException(
                        "Фильтры назначения и организации недоступны исполнителю.");
                }

                break;
            case WorkOrderActorRole.CityAdmin:
                if (scope == WorkOrderListScope.Acceptance)
                {
                    throw new WorkOrderValidationException(
                        "Фильтр acceptance доступен только Dispatcher.");
                }

                break;
            default:
                throw new WorkOrderValidationException("Неизвестная роль чтения.");
        }

        return (page, pageSize, scope);
    }

    private IQueryable<WorkOrder> BuildQuery(
        WorkOrderListFilter filter,
        WorkOrderActor actor,
        WorkOrderListScope scope,
        DateTimeOffset now)
    {
        IQueryable<WorkOrder> query = dbContext.WorkOrders.AsNoTracking();

        switch (actor.Role)
        {
            case WorkOrderActorRole.Dispatcher:
                {
                    var organizationId = actor.OrganizationId!.Value;
                    query = query.Where(workOrder => workOrder.ContractorId == organizationId);
                    query = scope switch
                    {
                        WorkOrderListScope.Acceptance => query.Where(workOrder =>
                            workOrder.Status == WorkOrderStatus.Assigned),
                        WorkOrderListScope.Active => query.Where(workOrder =>
                            workOrder.Status != WorkOrderStatus.Closed),
                        WorkOrderListScope.History => query.Where(workOrder =>
                            workOrder.Status == WorkOrderStatus.Closed),
                        WorkOrderListScope.All => query,
                        _ => throw new WorkOrderValidationException("Неизвестная область списка."),
                    };
                    break;
                }

            case WorkOrderActorRole.Worker:
                {
                    var organizationId = actor.OrganizationId!.Value;
                    var actorId = actor.UserId;
                    query = query.Where(workOrder => workOrder.ContractorId == organizationId);
                    query = scope switch
                    {
                        WorkOrderListScope.Active => query.Where(workOrder =>
                            workOrder.Status != WorkOrderStatus.Closed
                            && workOrder.Assignments.Any(assignment =>
                                assignment.Status == WorkOrderAssignmentStatus.Assigned
                                && assignment.Workers.Any(worker => worker.WorkerId == actorId))),
                        WorkOrderListScope.History => query.Where(workOrder =>
                            workOrder.Status == WorkOrderStatus.Closed
                            && workOrder.Assignments.Any(assignment =>
                                assignment.Status == WorkOrderAssignmentStatus.Completed
                                && assignment.Workers.Any(worker => worker.WorkerId == actorId))),
                        _ => throw new WorkOrderValidationException("Неизвестная область списка."),
                    };
                    break;
                }

            case WorkOrderActorRole.CityAdmin:
                query = scope switch
                {
                    WorkOrderListScope.Active => query.Where(workOrder =>
                        workOrder.Status != WorkOrderStatus.Closed),
                    WorkOrderListScope.History => query.Where(workOrder =>
                        workOrder.Status == WorkOrderStatus.Closed),
                    WorkOrderListScope.All => query,
                    _ => throw new WorkOrderValidationException("Неизвестная область списка."),
                };
                break;

            default:
                throw new WorkOrderValidationException("Неизвестная роль чтения.");
        }

        if (filter.Statuses is { Count: > 0 })
        {
            var statuses = filter.Statuses.ToArray();
            query = query.Where(workOrder => statuses.Contains(workOrder.Status));
        }

        if (!string.IsNullOrWhiteSpace(filter.CategoryCode))
        {
            var categoryCode = filter.CategoryCode.Trim();
            query = query.Where(workOrder => workOrder.CategoryCode == categoryCode);
        }

        if (!string.IsNullOrWhiteSpace(filter.CityCode))
        {
            var cityCode = filter.CityCode.Trim();
            query = query.Where(workOrder => workOrder.CityCode == cityCode);
        }

        if (filter.Overdue is { } overdue)
        {
            query = overdue
                ? query.Where(workOrder => workOrder.SlaIntervals.Any(interval =>
                    interval.StoppedAt == null && interval.ResolutionDeadline < now))
                : query.Where(workOrder => !workOrder.SlaIntervals.Any(interval =>
                    interval.StoppedAt == null && interval.ResolutionDeadline < now));
        }

        query = ApplyAssignmentFilters(query, filter, actor.Role);

        if (filter.CompletionStatus is { } completionStatus)
        {
            query = query.Where(workOrder => workOrder.Completions
                .OrderByDescending(completion => completion.SubmittedAt)
                .ThenByDescending(completion => completion.Id)
                .Select(completion => (WorkCompletionStatus?)completion.Status)
                .FirstOrDefault() == completionStatus);
        }

        if (filter.CreatedFrom is { } createdFrom)
        {
            query = query.Where(workOrder => workOrder.CreatedAt >= createdFrom);
        }

        if (filter.CreatedTo is { } createdTo)
        {
            query = query.Where(workOrder => workOrder.CreatedAt <= createdTo);
        }

        if (filter.ContractorId is { } contractorId)
        {
            query = query.Where(workOrder => workOrder.ContractorId == contractorId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            if (Guid.TryParse(search, out var searchId))
            {
                query = query.Where(workOrder =>
                    workOrder.Id == searchId
                    || workOrder.PrimaryIncidentId == searchId
                    || workOrder.AssetId == searchId);
            }
            else
            {
                var normalizedSearch = search.ToLowerInvariant();
#pragma warning disable CA1862 // EF Core does not translate the StringComparison overload.
                query = query.Where(workOrder =>
                    workOrder.AddressText != null
                    && workOrder.AddressText.ToLower().Contains(normalizedSearch));
#pragma warning restore CA1862
            }
        }

        return query;
    }

    private static IQueryable<WorkOrder> ApplyAssignmentFilters(
        IQueryable<WorkOrder> query,
        WorkOrderListFilter filter,
        WorkOrderActorRole role)
    {
        if (role == WorkOrderActorRole.Worker)
        {
            return query;
        }

        if (filter.AssignmentState is { } assignmentState)
        {
            query = assignmentState switch
            {
                WorkOrderAssignmentFilter.Unassigned => query.Where(workOrder =>
                    !workOrder.Assignments.Any(assignment =>
                        (assignment.Status == WorkOrderAssignmentStatus.Assigned
                            && workOrder.Status != WorkOrderStatus.Closed)
                        || (assignment.Status == WorkOrderAssignmentStatus.Completed
                            && workOrder.Status == WorkOrderStatus.Closed))),
                WorkOrderAssignmentFilter.Assigned => query.Where(workOrder =>
                    workOrder.Assignments.Any(assignment =>
                        assignment.Status == WorkOrderAssignmentStatus.Assigned
                        && workOrder.Status != WorkOrderStatus.Closed)),
                WorkOrderAssignmentFilter.Completed => query.Where(workOrder =>
                    workOrder.Assignments.Any(assignment =>
                        assignment.Status == WorkOrderAssignmentStatus.Completed
                        && workOrder.Status == WorkOrderStatus.Closed)),
                _ => throw new WorkOrderValidationException("Неизвестный фильтр назначения."),
            };
        }

        if (filter.WorkerId is { } workerId)
        {
            query = query.Where(workOrder => workOrder.Assignments.Any(assignment =>
                ((assignment.Status == WorkOrderAssignmentStatus.Assigned
                        && workOrder.Status != WorkOrderStatus.Closed)
                    || (assignment.Status == WorkOrderAssignmentStatus.Completed
                        && workOrder.Status == WorkOrderStatus.Closed))
                && assignment.Workers.Any(worker => worker.WorkerId == workerId)));
        }

        if (filter.TeamId is { } teamId)
        {
            query = query.Where(workOrder => workOrder.Assignments.Any(assignment =>
                ((assignment.Status == WorkOrderAssignmentStatus.Assigned
                        && workOrder.Status != WorkOrderStatus.Closed)
                    || (assignment.Status == WorkOrderAssignmentStatus.Completed
                        && workOrder.Status == WorkOrderStatus.Closed))
                && assignment.TeamId == teamId));
        }

        return query;
    }

    private static async Task<(IReadOnlyList<WorkOrderListRow> Items, int TotalCount, int TotalPages)> LoadPageAsync(
        IQueryable<WorkOrder> query,
        WorkOrderListFilter filter,
        WorkOrderListScope scope,
        WorkOrderActor actor,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var totalCount = await query.CountAsync(cancellationToken);
        var (sort, order) = ResolveSort(filter, scope);
        var ordered = ApplySort(query, sort, order);
        var rows = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(ProjectRow(actor.UserId))
            .ToListAsync(cancellationToken);
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)pageSize);

        return (rows, totalCount, totalPages);
    }

    private static (WorkOrderListSort Sort, WorkOrderListOrder Order) ResolveSort(
        WorkOrderListFilter filter,
        WorkOrderListScope scope)
    {
        if (filter.Sort is { } sort)
        {
            var defaultOrder = sort is WorkOrderListSort.ReactionDeadline
                or WorkOrderListSort.ResolutionDeadline
                ? WorkOrderListOrder.Asc
                : WorkOrderListOrder.Desc;
            return (sort, filter.Order ?? defaultOrder);
        }

        var defaultSort = scope switch
        {
            WorkOrderListScope.Acceptance => WorkOrderListSort.ReactionDeadline,
            WorkOrderListScope.Active => WorkOrderListSort.ReactionDeadline,
            WorkOrderListScope.History => WorkOrderListSort.ClosedAt,
            WorkOrderListScope.All => WorkOrderListSort.UpdatedAt,
            _ => throw new WorkOrderValidationException("Неизвестная область списка."),
        };
        var defaultSortOrder = defaultSort is WorkOrderListSort.ReactionDeadline
            or WorkOrderListSort.ResolutionDeadline
            ? WorkOrderListOrder.Asc
            : WorkOrderListOrder.Desc;

        return (defaultSort, filter.Order ?? defaultSortOrder);
    }

    private static IOrderedQueryable<WorkOrder> ApplySort(
        IQueryable<WorkOrder> query,
        WorkOrderListSort sort,
        WorkOrderListOrder order)
    {
        return sort switch
        {
            WorkOrderListSort.ReactionDeadline => order == WorkOrderListOrder.Asc
                ? query
                    .OrderBy(workOrder => workOrder.SlaIntervals
                        .OrderByDescending(interval => interval.IntervalIndex)
                        .Select(interval => (DateTimeOffset?)interval.ReactionDeadline)
                        .FirstOrDefault())
                    .ThenBy(workOrder => workOrder.Id)
                : query
                    .OrderByDescending(workOrder => workOrder.SlaIntervals
                        .OrderByDescending(interval => interval.IntervalIndex)
                        .Select(interval => (DateTimeOffset?)interval.ReactionDeadline)
                        .FirstOrDefault())
                    .ThenBy(workOrder => workOrder.Id),
            WorkOrderListSort.ResolutionDeadline => order == WorkOrderListOrder.Asc
                ? query
                    .OrderBy(workOrder => workOrder.SlaIntervals
                        .OrderByDescending(interval => interval.IntervalIndex)
                        .Select(interval => (DateTimeOffset?)interval.ResolutionDeadline)
                        .FirstOrDefault())
                    .ThenBy(workOrder => workOrder.Id)
                : query
                    .OrderByDescending(workOrder => workOrder.SlaIntervals
                        .OrderByDescending(interval => interval.IntervalIndex)
                        .Select(interval => (DateTimeOffset?)interval.ResolutionDeadline)
                        .FirstOrDefault())
                    .ThenBy(workOrder => workOrder.Id),
            WorkOrderListSort.UpdatedAt => order == WorkOrderListOrder.Asc
                ? query.OrderBy(workOrder => workOrder.UpdatedAt).ThenBy(workOrder => workOrder.Id)
                : query.OrderByDescending(workOrder => workOrder.UpdatedAt).ThenBy(workOrder => workOrder.Id),
            WorkOrderListSort.CreatedAt => order == WorkOrderListOrder.Asc
                ? query.OrderBy(workOrder => workOrder.CreatedAt).ThenBy(workOrder => workOrder.Id)
                : query.OrderByDescending(workOrder => workOrder.CreatedAt).ThenBy(workOrder => workOrder.Id),
            WorkOrderListSort.ClosedAt => order == WorkOrderListOrder.Asc
                ? query.OrderBy(workOrder => workOrder.ClosedAt).ThenBy(workOrder => workOrder.Id)
                : query.OrderByDescending(workOrder => workOrder.ClosedAt).ThenBy(workOrder => workOrder.Id),
            _ => throw new WorkOrderValidationException("Неизвестное поле сортировки."),
        };
    }

    private static Expression<Func<WorkOrder, WorkOrderListRow>> ProjectRow(Guid actorId)
        => workOrder => new WorkOrderListRow(
            workOrder.Id,
            workOrder.PrimaryIncidentId,
            workOrder.CategoryCode,
            workOrder.AddressText,
            workOrder.CityCode,
            workOrder.ContractorId,
            workOrder.Status,
            workOrder.CloseReason,
            workOrder.ManualReviewReason,
            workOrder.SourceComplaintId,
            workOrder.CreatedAt,
            workOrder.UpdatedAt,
            workOrder.AssignedAt,
            workOrder.ClosedAt,
            workOrder.SlaIntervals
                .OrderByDescending(interval => interval.IntervalIndex)
                .Select(interval => new SlaRow(
                    interval.Priority,
                    interval.ReactionDeadline,
                    interval.ResolutionDeadline,
                    interval.StoppedAt,
                    interval.StopReason))
                .FirstOrDefault(),
            workOrder.Assignments
                .Where(assignment =>
                    (assignment.Status == WorkOrderAssignmentStatus.Assigned
                        && workOrder.Status != WorkOrderStatus.Closed)
                    || (assignment.Status == WorkOrderAssignmentStatus.Completed
                        && workOrder.Status == WorkOrderStatus.Closed))
                .OrderByDescending(assignment =>
                    assignment.Status == WorkOrderAssignmentStatus.Completed)
                .ThenByDescending(assignment => assignment.ClosedAt)
                .Select(assignment => new AssignmentRow(
                    assignment.Id,
                    assignment.Status,
                    assignment.TargetKind,
                    assignment.TeamId,
                    assignment.AssignedAt,
                    assignment.Workers.Count,
                    assignment.Workers
                        .Where(worker => worker.Role == WorkOrderWorkerRole.LeadWorker)
                        .Select(worker => (Guid?)worker.WorkerId)
                        .FirstOrDefault()))
                .FirstOrDefault(),
            workOrder.Completions
                .OrderByDescending(completion => completion.SubmittedAt)
                .ThenByDescending(completion => completion.Id)
                .Select(completion => (WorkCompletionStatus?)completion.Status)
                .FirstOrDefault(),
            workOrder.Assignments
                .Where(assignment => assignment.Workers.Any(worker => worker.WorkerId == actorId))
                .SelectMany(assignment => assignment.Workers
                    .Where(worker => worker.WorkerId == actorId))
                .Select(worker => (WorkOrderWorkerRole?)worker.Role)
                .FirstOrDefault());

    private async Task FillDisplayNamesAsync(
        IReadOnlyList<WorkOrderListRow> rows,
        List<WorkOrderListItem> items,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return;
        }

        var organizationIds = items.Select(item => item.ContractorId).Distinct().ToArray();
        var organizationNames = await displayQuery.GetOrganizationNamesAsync(organizationIds, cancellationToken);

        var assignmentIds = rows
            .Where(row => row.Assignment is not null)
            .Select(row => row.Assignment!.Id)
            .Distinct()
            .ToArray();
        var teamIds = rows
            .Where(row => row.Assignment?.TeamId is not null)
            .Select(row => row.Assignment!.TeamId!.Value)
            .Distinct()
            .ToArray();

        IReadOnlyList<WorkerRoleRow> workerRows = [];
        if (assignmentIds.Length > 0)
        {
            workerRows = await (
                    from assignment in dbContext.WorkOrderAssignments.AsNoTracking()
                    where assignmentIds.Contains(assignment.Id)
                    from worker in assignment.Workers
                    select new WorkerRoleRow(
                        assignment.Id,
                        worker.WorkerId,
                        worker.Role))
                .ToListAsync(cancellationToken);
        }

        var workerIds = workerRows
            .Select(row => row.WorkerId)
            .Distinct()
            .ToArray();
        var workerNames = await displayQuery.GetWorkerNamesAsync(workerIds, cancellationToken);
        var teamNames = teamIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await displayQuery.GetTeamNamesAsync(teamIds, cancellationToken);

        var namesByAssignment = workerRows
            .GroupBy(row => row.AssignmentId)
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    return group
                        .OrderBy(row => RoleOrder(row.Role))
                        .ThenBy(row => row.WorkerId)
                        .Select(row => workerNames.GetValueOrDefault(row.WorkerId))
                        .Where(name => name is not null)
                        .Select(name => name!)
                        .ToArray();
                });

        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            var rowAssignment = rows[index].Assignment;
            var assignment = item.Assignment;

            if (assignment is not null && rowAssignment is not null)
            {
                IReadOnlyList<string> workerNamesForAssignment =
                    namesByAssignment.TryGetValue(rowAssignment.Id, out var names) ? names : [];
                assignment = assignment with
                {
                    TeamName = rowAssignment.TeamId is { } teamId
                        ? teamNames.GetValueOrDefault(teamId)
                        : null,
                    WorkerNames = workerNamesForAssignment,
                };
            }

            items[index] = item with
            {
                ContractorName = organizationNames.GetValueOrDefault(item.ContractorId) ?? item.ContractorName,
                Assignment = assignment,
            };
        }
    }

    private static int RoleOrder(WorkOrderWorkerRole role)
        => role switch
        {
            WorkOrderWorkerRole.Foreman => 0,
            WorkOrderWorkerRole.LeadWorker => 1,
            _ => 2,
        };

    private static string? NameOrNull(IReadOnlyDictionary<Guid, string> names, Guid id)
        => names.TryGetValue(id, out var name) ? name : null;

    private static WorkOrderListItem MapListItem(WorkOrderListRow row, DateTimeOffset now)
        => new(
            row.Id,
            row.PrimaryIncidentId,
            row.CategoryCode,
            row.AddressText,
            row.CityCode,
            row.Status.ToString(),
            row.Sla?.Priority,
            MapSla(row.Sla, now),
            row.Assignment is null
                ? null
                : new WorkOrderAssignmentListItem(
                    row.Assignment.Status.ToString(),
                    row.Assignment.WorkerCount,
                    row.Assignment.LeadWorkerId,
                    row.Assignment.TeamId,
                    row.Assignment.AssignedAt),
            row.LatestCompletionStatus?.ToString(),
            row.ContractorId,
            null,
            row.ManualReviewReason,
            row.CloseReason?.ToString(),
            row.CreatedAt,
            row.UpdatedAt,
            row.AssignedAt,
            row.ClosedAt,
            row.SourceComplaintId is not null);

    private static MyWorkOrderListItem MapWorkerItem(WorkOrderListRow row, DateTimeOffset now)
        => new(
            row.Id,
            row.PrimaryIncidentId,
            row.CategoryCode,
            row.AddressText,
            row.Status.ToString(),
            row.Sla?.Priority,
            MapSla(row.Sla, now),
            row.MyRole?.ToString(),
            row.Assignment?.TeamId,
            row.Assignment?.AssignedAt ?? row.AssignedAt,
            row.LatestCompletionStatus?.ToString(),
            row.CloseReason?.ToString(),
            row.ClosedAt);

    private static WorkOrderSlaListItem? MapSla(SlaRow? sla, DateTimeOffset now)
        => sla is null
            ? null
            : new WorkOrderSlaListItem(
                sla.Priority,
                sla.ReactionDeadline,
                sla.ResolutionDeadline,
                sla.StoppedAt,
                sla.StopReason?.ToString(),
                sla.StoppedAt is null && sla.ResolutionDeadline < now);

    private static void EnsureCardAccess(WorkOrder workOrder, WorkOrderActor actor)
    {
        if (actor.Role == WorkOrderActorRole.CityAdmin)
        {
            return;
        }

        if (actor.OrganizationId is not { } organizationId
            || workOrder.ContractorId != organizationId)
        {
            throw new WorkOrderAccessDeniedException(workOrder.Id);
        }

        if (actor.Role == WorkOrderActorRole.Dispatcher)
        {
            return;
        }

        if (actor.Role == WorkOrderActorRole.Worker
            && workOrder.Assignments.Any(assignment =>
                assignment.Status is (WorkOrderAssignmentStatus.Assigned or WorkOrderAssignmentStatus.Completed)
                && assignment.Workers.Any(worker => worker.WorkerId == actor.UserId)))
        {
            return;
        }

        throw new WorkOrderAccessDeniedException(workOrder.Id);
    }

    private sealed record WorkOrderListRow(
        Guid Id,
        Guid PrimaryIncidentId,
        string CategoryCode,
        string? AddressText,
        string? CityCode,
        Guid ContractorId,
        WorkOrderStatus Status,
        WorkOrderCloseReason? CloseReason,
        string? ManualReviewReason,
        Guid? SourceComplaintId,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt,
        DateTimeOffset AssignedAt,
        DateTimeOffset? ClosedAt,
        SlaRow? Sla,
        AssignmentRow? Assignment,
        WorkCompletionStatus? LatestCompletionStatus,
        WorkOrderWorkerRole? MyRole);

    private sealed record SlaRow(
        string Priority,
        DateTimeOffset ReactionDeadline,
        DateTimeOffset ResolutionDeadline,
        DateTimeOffset? StoppedAt,
        SlaStopReason? StopReason);

    private sealed record WorkerRoleRow(
        Guid AssignmentId,
        Guid WorkerId,
        WorkOrderWorkerRole Role);

    private sealed record AssignmentRow(
        Guid Id,
        WorkOrderAssignmentStatus Status,
        WorkOrderAssignmentTargetKind TargetKind,
        Guid? TeamId,
        DateTimeOffset AssignedAt,
        int WorkerCount,
        Guid? LeadWorkerId);
}
