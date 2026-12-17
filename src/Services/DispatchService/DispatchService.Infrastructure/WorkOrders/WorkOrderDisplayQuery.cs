using DispatchService.Application.WorkOrders;
using DispatchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Infrastructure.WorkOrders;

/// <summary>
/// Читает отображаемые имена сотрудников, бригад и организаций из локальных проекций NSI.
/// </summary>
/// <param name="dbContext">Контекст Dispatch.</param>
public sealed class WorkOrderDisplayQuery(DispatchDbContext dbContext) : IWorkOrderDisplayQuery
{
    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, string>> GetWorkerNamesAsync(
        IReadOnlyCollection<Guid> workerIds,
        CancellationToken cancellationToken)
    {
        var ids = workerIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Empty();
        }

        return await dbContext.WorkerProjections
            .AsNoTracking()
            .Where(worker => ids.Contains(worker.Id))
            .ToDictionaryAsync(worker => worker.Id, worker => worker.DisplayName, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, string>> GetTeamNamesAsync(
        IReadOnlyCollection<Guid> teamIds,
        CancellationToken cancellationToken)
    {
        var ids = teamIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Empty();
        }

        return await dbContext.TeamProjections
            .AsNoTracking()
            .Where(team => ids.Contains(team.Id))
            .ToDictionaryAsync(team => team.Id, team => team.Name, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, string>> GetOrganizationNamesAsync(
        IReadOnlyCollection<Guid> organizationIds,
        CancellationToken cancellationToken)
    {
        var ids = organizationIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Empty();
        }

        return await dbContext.OrganizationProjections
            .AsNoTracking()
            .Where(organization => ids.Contains(organization.Id))
            .ToDictionaryAsync(
                organization => organization.Id,
                organization => organization.LegalName,
                cancellationToken);
    }

    private static Dictionary<Guid, string> Empty()
        => [];
}
