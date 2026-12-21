using IncidentService.Application.Incidents;
using IncidentService.Domain.Incidents;
using IncidentService.Domain.Reports;
using IncidentService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IncidentService.Infrastructure.Incidents;

/// <summary>Чтение обращений и инцидентов для жителя и CityAdmin.</summary>
/// <param name="dbContext">Контекст базы Incident.</param>
public sealed class IncidentReadQuery(IncidentDbContext dbContext) : IIncidentReadQuery
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    /// <inheritdoc />
    public async Task<IncidentPage<ReportListItem>> GetResidentReportsAsync(
        Guid residentId,
        ReportListFilter filter,
        CancellationToken cancellationToken)
    {
        var (page, pageSize) = NormalizePage(filter.Page, filter.PageSize);
        var query =
            from report in dbContext.Reports
            join incident in dbContext.Incidents on report.Id equals incident.ReportId
            where report.ResidentId == residentId
                && (filter.IncidentStatus == null || incident.Status == filter.IncidentStatus)
            select new { Report = report, Incident = incident };

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(item => item.Report.CreatedAt)
            .ThenByDescending(item => item.Report.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        var items = rows
            .Select(item => new ReportListItem(
                item.Report.Id,
                item.Incident.Id,
                item.Report.CategoryCode,
                item.Report.AddressText,
                item.Report.Status.ToString(),
                item.Incident.Status.ToString(),
                item.Report.CreatedAt,
                item.Incident.UpdatedAt))
            .ToArray();

        return ToPage(items, page, pageSize, totalCount);
    }

    /// <inheritdoc />
    public async Task<ReportView?> GetReportAsync(
        Guid reportId,
        Guid? residentId,
        bool isCityAdmin,
        CancellationToken cancellationToken)
    {
        var report = await dbContext.Reports
            .AsNoTracking()
            .Include(item => item.Attachments)
            .SingleOrDefaultAsync(item => item.Id == reportId, cancellationToken);

        if (report is null || (!isCityAdmin && report.ResidentId != residentId))
        {
            return null;
        }

        var incident = await dbContext.Incidents
            .AsNoTracking()
            .SingleAsync(item => item.ReportId == reportId, cancellationToken);
        var view = await BuildIncidentViewAsync(incident, report, cancellationToken);

        return new ReportView(
            report.Id,
            incident.Id,
            report.CategoryCode,
            report.Description,
            report.AddressText,
            report.AssetKindCode,
            report.Latitude,
            report.Longitude,
            [.. report.Attachments.Select(item => item.AttachmentId)],
            report.Status.ToString(),
            report.CreatedAt,
            report.ValidatedAt,
            view);
    }

    /// <inheritdoc />
    public Task<IncidentPage<IncidentListItem>> GetResidentIncidentsAsync(
        Guid residentId,
        IncidentListFilter filter,
        CancellationToken cancellationToken)
        => GetIncidentsAsync(filter, residentId, cancellationToken);

    /// <inheritdoc />
    public Task<IncidentPage<IncidentListItem>> GetCityIncidentsAsync(
        IncidentListFilter filter,
        CancellationToken cancellationToken)
        => GetIncidentsAsync(filter, residentId: null, cancellationToken);

    /// <inheritdoc />
    public async Task<IncidentView?> GetIncidentAsync(
        Guid incidentId,
        Guid? residentId,
        bool isCityAdmin,
        CancellationToken cancellationToken)
    {
        var incident = await dbContext.Incidents
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == incidentId, cancellationToken);
        if (incident is null)
        {
            return null;
        }

        var report = await dbContext.Reports
            .AsNoTracking()
            .Include(item => item.Attachments)
            .SingleOrDefaultAsync(item => item.Id == incident.ReportId, cancellationToken);
        if (report is null || (!isCityAdmin && report.ResidentId != residentId))
        {
            return null;
        }

        return await BuildIncidentViewAsync(incident, report, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IncidentResolutionView?> GetResolutionAsync(
        Guid incidentId,
        Guid? residentId,
        bool isCityAdmin,
        CancellationToken cancellationToken)
    {
        var incident = await dbContext.Incidents
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == incidentId, cancellationToken);
        if (incident is null)
        {
            return null;
        }

        var ownerId = await dbContext.Reports
            .AsNoTracking()
            .Where(report => report.Id == incident.ReportId)
            .Select(report => (Guid?)report.ResidentId)
            .SingleOrDefaultAsync(cancellationToken);
        if (ownerId is null || (!isCityAdmin && ownerId != residentId))
        {
            return null;
        }

        var window = await LoadCurrentWindowAsync(incident.Id, cancellationToken);

        return new IncidentResolutionView(
            incident.Id,
            incident.Status.ToString(),
            incident.CloseReason?.ToString(),
            incident.ClosedAt,
            window);
    }

    private async Task<IncidentPage<IncidentListItem>> GetIncidentsAsync(
        IncidentListFilter filter,
        Guid? residentId,
        CancellationToken cancellationToken)
    {
        var (page, pageSize) = NormalizePage(filter.Page, filter.PageSize);
        var categoryCode = string.IsNullOrWhiteSpace(filter.CategoryCode) ? null : filter.CategoryCode.Trim();
        var query =
            from incident in dbContext.Incidents
            join report in dbContext.Reports on incident.ReportId equals report.Id
            where residentId == null || report.ResidentId == residentId
            where filter.ResidentId == null || report.ResidentId == filter.ResidentId
            where filter.Status == null || incident.Status == filter.Status
            where categoryCode == null || incident.CategoryCode == categoryCode
            select incident;

        if (filter.WindowStatus is { } windowStatus)
        {
            query = query.Where(incident => dbContext.ComplaintWindows
                .Where(window => window.IncidentId == incident.Id)
                .OrderByDescending(window => window.OpenedAt)
                .ThenByDescending(window => window.Id)
                .Select(window => (ComplaintWindowStatus?)window.Status)
                .FirstOrDefault() == windowStatus);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var incidents = await query
            .OrderByDescending(incident => incident.UpdatedAt)
            .ThenByDescending(incident => incident.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var ids = incidents.Select(incident => incident.Id).ToArray();
        var reportIds = incidents.Select(incident => incident.ReportId).ToArray();
        var reports = await dbContext.Reports
            .AsNoTracking()
            .Where(report => reportIds.Contains(report.Id))
            .ToListAsync(cancellationToken);
        var windows = await LoadCurrentWindowsAsync(ids, cancellationToken);

        var reportByIncident = incidents.ToDictionary(
            incident => incident.Id,
            incident => reports.SingleOrDefault(report => report.Id == incident.ReportId));

        var items = incidents
            .Select(incident =>
            {
                var report = reportByIncident[incident.Id];
                return new IncidentListItem(
                    incident.Id,
                    incident.ReportId,
                    incident.CategoryCode,
                    report?.AddressText,
                    incident.Status.ToString(),
                    incident.CloseReason?.ToString(),
                    incident.RegisteredAt,
                    incident.UpdatedAt,
                    incident.ClosedAt,
                    windows.GetValueOrDefault(incident.Id));
            })
            .ToArray();

        return ToPage(items, page, pageSize, totalCount);
    }

    private async Task<IncidentView> BuildIncidentViewAsync(
        Incident incident,
        Report report,
        CancellationToken cancellationToken)
    {
        var window = await LoadCurrentWindowAsync(incident.Id, cancellationToken);
        var decisions = await dbContext.ResidentDecisions
            .AsNoTracking()
            .Where(decision => decision.IncidentId == incident.Id)
            .OrderByDescending(decision => decision.DecidedAt)
            .ThenByDescending(decision => decision.Id)
            .Select(decision => new ResidentDecisionView(
                decision.Id,
                decision.Decision.ToString(),
                decision.Comment,
                decision.DecidedAt))
            .ToListAsync(cancellationToken);

        return new IncidentView(
            incident.Id,
            incident.ReportId,
            report.ResidentId,
            incident.CategoryCode,
            report.Description,
            incident.AddressText,
            incident.AssetKindCode,
            incident.Latitude,
            incident.Longitude,
            incident.Status.ToString(),
            incident.CloseReason?.ToString(),
            incident.RegisteredAt,
            incident.ResolvedAt,
            incident.ClosedAt,
            incident.UpdatedAt,
            window,
            decisions,
            [.. report.Attachments.Select(item => item.AttachmentId)],
            incident.CloseComment);
    }

    private async Task<ComplaintWindowView?> LoadCurrentWindowAsync(
        Guid incidentId,
        CancellationToken cancellationToken)
    {
        var window = await dbContext.ComplaintWindows
            .AsNoTracking()
            .Where(item => item.IncidentId == incidentId)
            .OrderByDescending(item => item.OpenedAt)
            .ThenByDescending(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return window is null ? null : ToView(window);
    }

    private async Task<Dictionary<Guid, ComplaintWindowView>> LoadCurrentWindowsAsync(
        Guid[] incidentIds,
        CancellationToken cancellationToken)
    {
        var windows = await dbContext.ComplaintWindows
            .AsNoTracking()
            .Where(item => incidentIds.Contains(item.IncidentId))
            .OrderByDescending(item => item.OpenedAt)
            .ThenByDescending(item => item.Id)
            .ToListAsync(cancellationToken);

        return windows
            .GroupBy(item => item.IncidentId)
            .ToDictionary(group => group.Key, group => ToView(group.First()));
    }

    private static ComplaintWindowView ToView(IncidentComplaintWindow window)
        => new(
            window.Id,
            window.SourceWorkOrderId,
            window.Status.ToString(),
            window.OpenedAt,
            window.ExpiresAt,
            window.ClosedAt);

    private static (int Page, int PageSize) NormalizePage(int? page, int? pageSize)
    {
        var normalizedPage = page ?? 1;
        var normalizedPageSize = pageSize ?? DefaultPageSize;

        if (normalizedPage < 1)
        {
            throw new IncidentQueryValidationException("page должен быть не меньше 1.");
        }

        if (normalizedPageSize is < 1 or > MaxPageSize)
        {
            throw new IncidentQueryValidationException(
                $"pageSize должен быть от 1 до {MaxPageSize}.");
        }

        return (normalizedPage, normalizedPageSize);
    }

    private static IncidentPage<T> ToPage<T>(
        IReadOnlyList<T> items,
        int page,
        int pageSize,
        int totalCount)
        => new(
            items,
            page,
            pageSize,
            totalCount,
            totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize));

}
