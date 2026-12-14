using DispatchService.Application.WorkOrders;
using DispatchService.Domain.WorkOrders;
using DispatchService.Infrastructure.Behaviors;
using DispatchService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Integration.Tests.Dispatch;

/// <summary>
/// Проверяет, что MediatR behavior сохраняет команду и повторяет её после конфликта версии.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class TransactionalCommandBehaviorTests(PostgresFixture postgres) : IAsyncLifetime
{
    private string _connectionString = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_behavior_{Guid.CreateVersion7():N}",
            CancellationToken.None);

        await using var dbContext = CreateContext();
        await dbContext.Database.MigrateAsync();
    }

    /// <inheritdoc />
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Handle_OnConcurrencyConflict_ClearsAndRepeatsCommand()
    {
        var workOrderId = await SeedWorkOrderAsync();

        await using var staleContext = CreateContext();
        await using var currentContext = CreateContext();

        // Загружаем наряд в stale-контекст до того, как другой контекст его изменит.
        await staleContext.WorkOrders
            .Include(item => item.SlaIntervals)
            .SingleAsync(item => item.Id == workOrderId);

        var current = await currentContext.WorkOrders
            .Include(item => item.SlaIntervals)
            .SingleAsync(item => item.Id == workOrderId);
        current.Accept(Guid.CreateVersion7(), DateTimeOffset.UtcNow);
        await currentContext.SaveChangesAsync();

        var behavior = new TransactionalCommandBehavior<TestCommand, TestResponse>(staleContext);
        var attempts = 0;

        async Task<TestResponse> Next(CancellationToken cancellationToken)
        {
            attempts++;

            var workOrder = await staleContext.WorkOrders
                .Include(item => item.SlaIntervals)
                .SingleAsync(item => item.Id == workOrderId, cancellationToken);

            if (workOrder.Status == WorkOrderStatus.Assigned)
            {
                workOrder.Accept(Guid.CreateVersion7(), DateTimeOffset.UtcNow);
            }

            return new TestResponse(workOrder.Status.ToString());
        }

        var result = await behavior.Handle(new TestCommand(), Next, CancellationToken.None);

        Assert.Equal(2, attempts);
        Assert.Equal("Accepted", result.Status);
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

    private DispatchDbContext CreateContext()
        => new(new DbContextOptionsBuilder<DispatchDbContext>()
            .UseNpgsql(_connectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options);

    private sealed record TestCommand : ICommand<TestResponse>;

    private sealed record TestResponse(string Status);
}
