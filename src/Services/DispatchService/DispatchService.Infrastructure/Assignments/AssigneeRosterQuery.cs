using DispatchService.Application.Assignments;
using DispatchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Infrastructure.Assignments;

/// <summary>
/// Читает проекции сотрудников и бригад для назначения исполнителей.
/// </summary>
/// <param name="dbContext">Контекст Dispatch.</param>
public sealed class AssigneeRosterQuery(DispatchDbContext dbContext) : IAssigneeRosterQuery
{
    private const string ActiveStatus = "Active";

    /// <inheritdoc />
    public async Task<AssigneeWorker?> FindWorkerAsync(
        Guid workerId,
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var worker = await dbContext.WorkerProjections
            .AsNoTracking()
            .Where(item => item.Id == workerId && item.OrganizationId == organizationId)
            .Select(item => new
            {
                item.Id,
                item.OrganizationId,
                item.DisplayName,
                item.Role,
                item.CanBeLead,
                item.Status,
            })
            .SingleOrDefaultAsync(cancellationToken);

        return worker is null
            ? null
            : new AssigneeWorker(
                worker.Id,
                worker.OrganizationId,
                worker.DisplayName,
                worker.Role,
                worker.CanBeLead,
                worker.Status == ActiveStatus);
    }

    /// <inheritdoc />
    public async Task<AssigneeTeam?> FindTeamAsync(
        Guid teamId,
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var team = await dbContext.TeamProjections
            .AsNoTracking()
            .Where(item => item.Id == teamId && item.OrganizationId == organizationId)
            .Select(item => new
            {
                item.Id,
                item.OrganizationId,
                item.Name,
                item.IsActive,
                item.ForemanUserId,
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (team is null)
        {
            return null;
        }

        var rows = await (
                from member in dbContext.TeamMemberProjections.AsNoTracking()
                join worker in dbContext.WorkerProjections.AsNoTracking()
                    on member.EmployeeId equals worker.Id into workerJoin
                from worker in workerJoin.Where(item => item.OrganizationId == organizationId).DefaultIfEmpty()
                where member.TeamId == teamId
                orderby member.EmployeeId
                select new { member, worker })
            .ToListAsync(cancellationToken);

        var members = rows
            .Select(row => new AssigneeTeamMember(
                row.member.EmployeeId,
                row.member.RoleInTeam,
                row.member.IsActive,
                row.member.LeftAt,
                row.worker is null
                    ? null
                    : new AssigneeWorker(
                        row.worker.Id,
                        row.worker.OrganizationId,
                        row.worker.DisplayName,
                        row.worker.Role,
                        row.worker.CanBeLead,
                        row.worker.Status == ActiveStatus)))
            .ToArray();

        return new AssigneeTeam(
            team.Id,
            team.OrganizationId,
            team.Name,
            team.IsActive,
            team.ForemanUserId,
            members);
    }
}
