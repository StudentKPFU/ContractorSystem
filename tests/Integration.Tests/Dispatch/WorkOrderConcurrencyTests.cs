using DispatchService.Domain.WorkOrders;
using DispatchService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Integration.Tests.Dispatch;

/// <summary>
/// Проверяет явную версию <c>WorkOrder</c> как concurrency token.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class WorkOrderConcurrencyTests(PostgresFixture postgres) : IAsyncLifetime
{
    private string _connectionString = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_concurrency_{Guid.CreateVersion7():N}",
            CancellationToken.None);

        await using var dbContext = CreateContext();
        await dbContext.Database.MigrateAsync();
    }

    /// <inheritdoc />
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ConcurrentAccept_StaleContextGetsConcurrencyException()
    {
        var workOrderId = await SeedWorkOrderAsync();

        await using var firstContext = CreateContext();
        await using var secondContext = CreateContext();

        var first = await LoadAsync(firstContext, workOrderId);
        var second = await LoadAsync(secondContext, workOrderId);
        var now = DateTimeOffset.UtcNow;

        first.Accept(Guid.CreateVersion7(), now);
        await firstContext.SaveChangesAsync();

        second.Accept(Guid.CreateVersion7(), now);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => secondContext.SaveChangesAsync());

        await using var checkContext = CreateContext();
        var stored = await checkContext.WorkOrders
            .AsNoTracking()
            .Include(item => item.SlaIntervals)
            .SingleAsync(item => item.Id == workOrderId);

        Assert.Equal(WorkOrderStatus.Accepted, stored.Status);
        Assert.Equal(1, stored.Version);
    }

    private async Task<Guid> SeedWorkOrderAsync()
    {
        await using var dbContext = CreateContext();
        var workOrder = WorkOrder.Assign(
            primaryIncidentId: Guid.CreateVersion7(),
            categoryCode: "WATER",
            cityCode: "PERM",
            assetId: null,
            latitude: 55.75,
            longitude: 37.61,
            contractorId: Guid.CreateVersion7(),
            projectionVersion: 1,
            slaPlan: new SlaPlan(
                SlaRuleId: Guid.CreateVersion7(),
                Priority: "Normal",
                ReactionMinutes: 60,
                ResolutionMinutes: 480),
            triggerEventId: Guid.CreateVersion7(),
            now: DateTimeOffset.UtcNow);

        dbContext.WorkOrders.Add(workOrder);
        await dbContext.SaveChangesAsync();

        return workOrder.Id;
    }

    private static Task<WorkOrder> LoadAsync(DispatchDbContext dbContext, Guid workOrderId)
        => dbContext.WorkOrders
            .Include(item => item.SlaIntervals)
            .SingleAsync(item => item.Id == workOrderId);

    private DispatchDbContext CreateContext()
        => new(new DbContextOptionsBuilder<DispatchDbContext>()
            .UseNpgsql(_connectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options);
}
