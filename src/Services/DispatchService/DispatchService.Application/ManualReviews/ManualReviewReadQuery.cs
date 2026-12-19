using DispatchService.Application.Persistence;
using DispatchService.Application.WorkOrders;
using DispatchService.Domain.Reviews;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Application.ManualReviews;

/// <summary>Строит очередь и карточку ручных разборов поверх базы Dispatch.</summary>
/// <param name="dbContext">Доступ к данным Dispatch.</param>
public sealed class ManualReviewReadQuery(IDispatchDbContext dbContext) : IManualReviewReadQuery
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    /// <inheritdoc />
    public async Task<PagedResult<ManualReviewListItem>> GetListAsync(
        ManualReviewFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var page = filter.Page ?? 1;
        var pageSize = filter.PageSize ?? DefaultPageSize;
        if (page < 1)
        {
            throw new ManualReviewValidationException("Номер страницы должен быть положительным.");
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            throw new ManualReviewValidationException(
                $"Размер страницы должен быть от 1 до {MaxPageSize}.");
        }

        var status = filter.Status ?? ManualReviewStatus.Open;
        var query =
            from review in dbContext.ManualReviews.AsNoTracking()
            join workOrder in dbContext.WorkOrders.AsNoTracking()
                on review.WorkOrderId equals workOrder.Id
            where review.Status == status
            select new { review, workOrder };

        if (filter.Kind is { } kind)
        {
            query = query.Where(item => item.review.Kind == kind);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderBy(item => item.review.CreatedAt)
            .ThenBy(item => item.review.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(item => new ListRow(
                item.review.Id,
                item.review.WorkOrderId,
                item.review.IncidentId,
                item.review.Kind,
                item.review.Status,
                item.review.Reason,
                item.workOrder.CategoryCode,
                item.workOrder.AddressText,
                item.workOrder.ContractorId,
                item.review.CreatedAt,
                item.review.Decision,
                item.review.DecidedAt))
            .ToListAsync(cancellationToken);

        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)pageSize);

        return new PagedResult<ManualReviewListItem>(
            [
                .. rows.Select(row => new ManualReviewListItem(
                row.Id,
                row.WorkOrderId,
                row.IncidentId,
                row.Kind.ToString(),
                row.Status.ToString(),
                row.Reason,
                row.CategoryCode,
                row.AddressText,
                row.ContractorId,
                row.CreatedAt,
                row.Decision?.ToString(),
                row.DecidedAt)),
            ],
            page,
            pageSize,
            totalCount,
            totalPages);
    }

    /// <inheritdoc />
    public async Task<ManualReviewView> GetAsync(
        Guid manualReviewId,
        CancellationToken cancellationToken = default)
    {
        var review = await dbContext.ManualReviews
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == manualReviewId, cancellationToken)
            ?? throw new ManualReviewNotFoundException(manualReviewId);

        var workOrder = await dbContext.WorkOrders
            .AsNoTracking()
            .SingleAsync(item => item.Id == review.WorkOrderId, cancellationToken);
        var linkedIds = await dbContext.WorkOrderIncidents
            .AsNoTracking()
            .Where(link => link.WorkOrderId == review.WorkOrderId)
            .Select(link => link.IncidentId)
            .ToListAsync(cancellationToken);

        var incidentIds = new List<Guid> { workOrder.PrimaryIncidentId };
        incidentIds.AddRange(linkedIds
            .Where(id => id != workOrder.PrimaryIncidentId)
            .Distinct()
            .OrderBy(id => id));

        return new ManualReviewView(
            review.Id,
            review.WorkOrderId,
            review.IncidentId,
            review.Kind.ToString(),
            review.Status.ToString(),
            review.Reason,
            review.ResidentComment,
            workOrder.CategoryCode,
            workOrder.AddressText,
            workOrder.ContractorId,
            incidentIds,
            [.. ManualReview.AllowedDecisions(review.Kind).Select(decision => decision.ToString())],
            review.Decision?.ToString(),
            review.DecisionReason,
            review.NewContractorId,
            review.ResultWorkOrderId,
            review.DecidedBy,
            review.DecidedAt,
            review.CreatedAt);
    }

    private sealed record ListRow(
        Guid Id,
        Guid WorkOrderId,
        Guid IncidentId,
        ManualReviewKind Kind,
        ManualReviewStatus Status,
        string Reason,
        string CategoryCode,
        string? AddressText,
        Guid ContractorId,
        DateTimeOffset CreatedAt,
        ManualReviewDecision? Decision,
        DateTimeOffset? DecidedAt);
}
