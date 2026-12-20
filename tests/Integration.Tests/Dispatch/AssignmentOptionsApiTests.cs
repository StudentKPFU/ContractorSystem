using System.Net;
using System.Net.Http.Json;
using DispatchService.Application.Assignments;
using DispatchService.Infrastructure.Persistence;
using DispatchService.Infrastructure.Projections;
using Integration.Tests.Fixtures;
using Integration.Tests.Reports;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integration.Tests.Dispatch;

/// <summary>Проверяет endpoint вариантов назначения для диспетчера (UI-03, STUB-19).</summary>
[Collection(PostgresCollection.Name)]
public sealed class AssignmentOptionsApiTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly Guid _contractorId = Guid.CreateVersion7();
    private readonly Guid _otherContractorId = Guid.CreateVersion7();
    private readonly Guid _activeWorkerId = Guid.CreateVersion7();
    private readonly Guid _foremanId = Guid.CreateVersion7();
    private readonly Guid _inactiveWorkerId = Guid.CreateVersion7();
    private readonly Guid _dispatcherEmployeeId = Guid.CreateVersion7();
    private readonly Guid _otherOrgWorkerId = Guid.CreateVersion7();
    private readonly Guid _activeTeamId = Guid.CreateVersion7();
    private readonly Guid _inactiveTeamId = Guid.CreateVersion7();
    private readonly Guid _leftWorkerId = Guid.CreateVersion7();
    private DispatchApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_options_{Guid.CreateVersion7():N}",
            CancellationToken.None);

        _factory = new DispatchApiFactory(connectionString);
        _client = _factory.CreateClient();

        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        dbContext.WorkerProjections.AddRange(
            new WorkerProjection
            {
                Id = _activeWorkerId,
                OrganizationId = _contractorId,
                DisplayName = "Ivan Petrov",
                Role = "Worker",
                CanBeLead = true,
                Status = "Active",
            },
            new WorkerProjection
            {
                Id = _foremanId,
                OrganizationId = _contractorId,
                DisplayName = "Sergey Sidorov",
                Role = "Foreman",
                CanBeLead = true,
                Status = "Active",
            },
            new WorkerProjection
            {
                Id = _inactiveWorkerId,
                OrganizationId = _contractorId,
                DisplayName = "Inactive Worker",
                Role = "Worker",
                CanBeLead = false,
                Status = "Inactive",
            },
            new WorkerProjection
            {
                Id = _leftWorkerId,
                OrganizationId = _contractorId,
                DisplayName = "Left Worker",
                Role = "Worker",
                CanBeLead = false,
                Status = "Active",
            },
            new WorkerProjection
            {
                Id = _dispatcherEmployeeId,
                OrganizationId = _contractorId,
                DisplayName = "Dispatcher Person",
                Role = "Dispatcher",
                CanBeLead = false,
                Status = "Active",
            },
            new WorkerProjection
            {
                Id = _otherOrgWorkerId,
                OrganizationId = _otherContractorId,
                DisplayName = "Other Org Worker",
                Role = "Worker",
                CanBeLead = true,
                Status = "Active",
            });
        dbContext.TeamProjections.AddRange(
            new TeamProjection
            {
                Id = _activeTeamId,
                OrganizationId = _contractorId,
                Name = "Crew 1",
                Kind = "Crew",
                ForemanUserId = _foremanId,
                MemberCount = 3,
                IsActive = true,
            },
            new TeamProjection
            {
                Id = _inactiveTeamId,
                OrganizationId = _contractorId,
                Name = "Old Crew",
                Kind = "Crew",
                ForemanUserId = null,
                MemberCount = 0,
                IsActive = false,
            });
        dbContext.TeamMemberProjections.AddRange(
            new TeamMemberProjection
            {
                TeamId = _activeTeamId,
                EmployeeId = _foremanId,
                RoleInTeam = "Foreman",
                IsActive = true,
                JoinedAt = DateTimeOffset.UtcNow,
            },
            new TeamMemberProjection
            {
                TeamId = _activeTeamId,
                EmployeeId = _activeWorkerId,
                RoleInTeam = "Worker",
                IsActive = true,
                JoinedAt = DateTimeOffset.UtcNow,
            },
            new TeamMemberProjection
            {
                TeamId = _activeTeamId,
                EmployeeId = _leftWorkerId,
                RoleInTeam = "Worker",
                IsActive = false,
                JoinedAt = DateTimeOffset.UtcNow,
                LeftAt = DateTimeOffset.UtcNow,
            });
        await dbContext.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task GetOptions_ReturnsActiveAssignableWorkersAndTeamsOfOrganization()
    {
        var response = await SendAsync(HttpMethod.Get, "/api/v1/assignment-options", _contractorId, "Dispatcher");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var options = await response.Content.ReadFromJsonAsync<AssignmentOptions>();
        Assert.NotNull(options);
        Guid[] expectedWorkerIds = [_activeWorkerId, _leftWorkerId, _foremanId];
        Assert.Equal(
            expectedWorkerIds,
            options!.Workers.Select(worker => worker.Id).ToArray());
        Assert.DoesNotContain(options.Workers, worker => worker.Id == _inactiveWorkerId);
        Assert.DoesNotContain(options.Workers, worker => worker.Id == _dispatcherEmployeeId);
        Assert.DoesNotContain(options.Workers, worker => worker.Id == _otherOrgWorkerId);
        var worker = Assert.Single(options.Workers, item => item.Id == _activeWorkerId);
        Assert.Equal("Ivan Petrov", worker.DisplayName);
        Assert.Equal("Worker", worker.Role);
        Assert.True(worker.CanBeLead);

        var team = Assert.Single(options.Teams);
        Assert.Equal(_activeTeamId, team.Id);
        Assert.Equal("Crew 1", team.Name);
        Assert.Equal(_foremanId, team.ForemanWorkerId);
        Assert.Equal("Sergey Sidorov", team.ForemanDisplayName);
        Guid[] expectedMemberIds = [_activeWorkerId, _foremanId];
        Assert.Equal(
            expectedMemberIds,
            team.Members.Select(member => member.WorkerId).ToArray());
        Assert.DoesNotContain(team.Members, member => member.WorkerId == _leftWorkerId);
    }

    [Fact]
    public async Task GetOptions_WorkerRoleForbidden()
    {
        var response = await SendAsync(HttpMethod.Get, "/api/v1/assignment-options", _contractorId, "Worker");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetOptions_WithoutOrganizationForbidden()
    {
        var response = await SendAsync(
            HttpMethod.Get,
            "/api/v1/assignment-options",
            organizationId: null,
            role: "Dispatcher");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        Guid? organizationId,
        string role)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add(TestAuthHandler.EmployeeIdHeader, Guid.CreateVersion7().ToString());
        request.Headers.Add(TestAuthHandler.RolesHeader, role);
        if (organizationId is { } organization)
        {
            request.Headers.Add(TestAuthHandler.OrganizationIdHeader, organization.ToString());
        }

        return await _client.SendAsync(request);
    }
}
