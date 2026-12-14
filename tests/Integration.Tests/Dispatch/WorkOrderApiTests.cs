using System.Net;
using System.Net.Http.Json;
using DispatchService.Application.WorkOrders;
using DispatchService.Domain.WorkOrders;
using DispatchService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Integration.Tests.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integration.Tests.Dispatch;

/// <summary>
/// Проверяет JWT-аутентификацию, <c>organizationId</c> и чтение карточки наряда.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class WorkOrderApiTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly Guid _contractorId = Guid.CreateVersion7();
    private DispatchApiFactory _factory = default!;
    private HttpClient _client = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_api_{Guid.CreateVersion7():N}",
            CancellationToken.None);

        _factory = new DispatchApiFactory(connectionString);
        _client = _factory.CreateClient();
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Get_WithoutAuthentication_ReturnsUnauthorized()
    {
        var workOrderId = await SeedWorkOrderAsync();

        var response = await _client.GetAsync($"/api/v1/work-orders/{workOrderId}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_AsWorker_ReturnsForbidden()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var request = CreateRequest(workOrderId, actorId: Guid.CreateVersion7(), _contractorId, "Worker");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Get_WithoutOrganization_ReturnsForbidden()
    {
        var workOrderId = await SeedWorkOrderAsync();
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/v1/work-orders/{workOrderId}");
        request.Headers.Add(TestAuthHandler.EmployeeIdHeader, Guid.CreateVersion7().ToString());
        request.Headers.Add(TestAuthHandler.RolesHeader, "Dispatcher");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Get_ForeignOrganization_ReturnsForbidden()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var request = CreateRequest(workOrderId, actorId: Guid.CreateVersion7(), Guid.CreateVersion7(), "Dispatcher");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Get_UnknownWorkOrder_ReturnsNotFound()
    {
        var request = CreateRequest(Guid.CreateVersion7(), Guid.CreateVersion7(), _contractorId, "Dispatcher");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_OwnWorkOrder_ReturnsCardWithSlaInterval()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var request = CreateRequest(workOrderId, actorId: Guid.CreateVersion7(), _contractorId, "Dispatcher");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<WorkOrderView>();

        Assert.NotNull(body);
        Assert.Equal(workOrderId, body.Id);
        Assert.Equal("Assigned", body.Status);
        Assert.Equal("PERM", body.CityCode);
        Assert.NotNull(body.SlaInterval);
        Assert.Equal(1, body.SlaInterval.IntervalIndex);
        Assert.Equal("Normal", body.SlaInterval.Priority);
        Assert.Null(body.SlaInterval.StopReason);
        Assert.Null(body.SlaInterval.StoppedAt);
    }

    private async Task<Guid> SeedWorkOrderAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        var now = DateTimeOffset.UtcNow;
        var workOrder = WorkOrder.Assign(
            primaryIncidentId: Guid.CreateVersion7(),
            categoryCode: "WATER",
            cityCode: "PERM",
            assetId: null,
            latitude: 55.75,
            longitude: 37.61,
            contractorId: _contractorId,
            projectionVersion: 1,
            slaPlan: new SlaPlan(
                SlaRuleId: Guid.CreateVersion7(),
                Priority: "Normal",
                ReactionMinutes: 60,
                ResolutionMinutes: 480),
            triggerEventId: Guid.CreateVersion7(),
            now: now);

        dbContext.WorkOrders.Add(workOrder);
        await dbContext.SaveChangesAsync();

        return workOrder.Id;
    }

    private static HttpRequestMessage CreateRequest(
        Guid workOrderId,
        Guid actorId,
        Guid organizationId,
        string role)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/v1/work-orders/{workOrderId}");

        request.Headers.Add(TestAuthHandler.EmployeeIdHeader, actorId.ToString());
        request.Headers.Add(TestAuthHandler.OrganizationIdHeader, organizationId.ToString());
        request.Headers.Add(TestAuthHandler.RolesHeader, role);

        return request;
    }
}
