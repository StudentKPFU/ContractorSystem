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
    private const string WorkerRole = "Worker";
    private const string ForemanRole = "Foreman";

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

    /// <inheritdoc />
    public async Task<AssignmentOptions> GetAssignmentOptionsAsync(
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var workers = await dbContext.WorkerProjections
            .AsNoTracking()
            .Where(item => item.OrganizationId == organizationId
                && item.Status == ActiveStatus
                && (item.Role == WorkerRole || item.Role == ForemanRole))
            .Select(item => new
            {
                item.Id,
                item.DisplayName,
                item.Role,
                item.CanBeLead,
            })
            .ToListAsync(cancellationToken);

        var teams = await dbContext.TeamProjections
            .AsNoTracking()
            .Where(item => item.OrganizationId == organizationId && item.IsActive)
            .Select(item => new
            {
                item.Id,
                item.Name,
                item.ForemanUserId,
            })
            .ToListAsync(cancellationToken);

        var teamIds = teams.Select(team => team.Id).ToArray();
        var membersByTeam = new Dictionary<Guid, List<AssignmentTeamMemberOption>>();

        if (teamIds.Length > 0)
        {
            var memberRows = await (
                    from member in dbContext.TeamMemberProjections.AsNoTracking()
                    join worker in dbContext.WorkerProjections.AsNoTracking()
                        on member.EmployeeId equals worker.Id
                    where teamIds.Contains(member.TeamId)
                        && member.IsActive
                        && member.LeftAt == null
                        && worker.OrganizationId == organizationId
                        && worker.Status == ActiveStatus
                        && (worker.Role == WorkerRole || worker.Role == ForemanRole)
                    select new
                    {
                        member.TeamId,
                        member.EmployeeId,
                        worker.DisplayName,
                        worker.Role,
                        worker.CanBeLead,
                    })
                .ToListAsync(cancellationToken);

            foreach (var row in memberRows)
            {
                if (!membersByTeam.TryGetValue(row.TeamId, out var members))
                {
                    members = [];
                    membersByTeam[row.TeamId] = members;
                }

                members.Add(new AssignmentTeamMemberOption(
                    row.EmployeeId,
                    row.DisplayName,
                    row.Role,
                    row.CanBeLead));
            }

            foreach (var members in membersByTeam.Values)
            {
                members.Sort(static (left, right) =>
                {
                    var byName = StringComparer.Ordinal.Compare(left.DisplayName, right.DisplayName);
                    return byName != 0 ? byName : left.WorkerId.CompareTo(right.WorkerId);
                });
            }
        }

        var foremanIds = teams
            .Where(team => team.ForemanUserId is not null)
            .Select(team => team.ForemanUserId!.Value)
            .Distinct()
            .ToArray();
        Dictionary<Guid, string> foremanNames = foremanIds.Length == 0
            ? []
            : await dbContext.WorkerProjections
                .AsNoTracking()
                .Where(item => item.OrganizationId == organizationId && foremanIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, item => item.DisplayName, cancellationToken);

        var workerOptions = workers
            .OrderBy(worker => worker.DisplayName, StringComparer.Ordinal)
            .ThenBy(worker => worker.Id)
            .Select(worker => new AssignmentWorkerOption(
                worker.Id,
                worker.DisplayName,
                worker.Role,
                worker.CanBeLead))
            .ToArray();

        var teamOptions = teams
            .OrderBy(team => team.Name, StringComparer.Ordinal)
            .ThenBy(team => team.Id)
            .Select(team =>
            {
                IReadOnlyList<AssignmentTeamMemberOption> members =
                    membersByTeam.TryGetValue(team.Id, out var teamMembers) ? teamMembers : [];
                var foremanName = team.ForemanUserId is { } foremanId
                    ? foremanNames.GetValueOrDefault(foremanId)
                    : null;

                return new AssignmentTeamOption(
                    team.Id,
                    team.Name,
                    team.ForemanUserId,
                    foremanName,
                    members);
            })
            .ToArray();

        return new AssignmentOptions(workerOptions, teamOptions);
    }
}
