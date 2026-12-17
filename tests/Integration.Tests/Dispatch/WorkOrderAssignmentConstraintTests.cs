using DispatchService.Domain.WorkOrders;
using DispatchService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Integration.Tests.Dispatch;

/// <summary>
/// Проверяет частичный уникальный индекс активного назначения.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class WorkOrderAssignmentConstraintTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const string ActiveAssignmentIndex = "uq_work_order_active_assignment";

    private string _connectionString = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_assignment_constraint_{Guid.CreateVersion7():N}",
            CancellationToken.None);

        await using var dbContext = CreateContext();
        await dbContext.Database.MigrateAsync();
    }

    /// <inheritdoc />
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task TwoActiveAssignments_AreRejectedByPartialUniqueIndex()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var first = WorkOrderAssignment.AssignToWorker(
            workOrderId,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            DateTimeOffset.UtcNow);
        var second = WorkOrderAssignment.AssignToWorker(
            workOrderId,
            first.ContractorId,
            Guid.CreateVersion7(),
            DateTimeOffset.UtcNow);

        await using var dbContext = CreateContext();
        dbContext.WorkOrderAssignments.Add(first);
        await dbContext.SaveChangesAsync();
        dbContext.WorkOrderAssignments.Add(second);

        var exception = await Record.ExceptionAsync(() => dbContext.SaveChangesAsync());
        var postgres = exception switch
        {
            PostgresException direct => direct,
            DbUpdateException { InnerException: PostgresException wrapped } => wrapped,
            _ => throw new Xunit.Sdk.XunitException(
                $"Ожидалось нарушение уникальности, получено: {exception?.GetType().FullName ?? "(null)"}."),
        };

        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
        Assert.Equal(ActiveAssignmentIndex, postgres.ConstraintName);
    }

    [Fact]
    public async Task ReplacingActiveAssignment_WithTwoSaveChangesInTransaction_IsAccepted()
    {
        var workOrderId = await SeedWorkOrderAsync();
        var contractorId = Guid.CreateVersion7();
        var now = DateTimeOffset.UtcNow;
        var first = WorkOrderAssignment.AssignToWorker(
            workOrderId,
            contractorId,
            Guid.CreateVersion7(),
            now);

        await using var dbContext = CreateContext();
        dbContext.WorkOrderAssignments.Add(first);
        await dbContext.SaveChangesAsync();

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        first.Supersede(now.AddMinutes(1));
        await dbContext.SaveChangesAsync();

        var next = WorkOrderAssignment.AssignToWorker(
            workOrderId,
            contractorId,
            Guid.CreateVersion7(),
            now.AddMinutes(1));

        dbContext.WorkOrderAssignments.Add(next);
        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        var assignments = await dbContext.WorkOrderAssignments
            .AsNoTracking()
            .Where(item => item.WorkOrderId == workOrderId)
            .ToListAsync();

        Assert.Single(assignments, assignment => assignment.Status == WorkOrderAssignmentStatus.Assigned);
        Assert.Single(assignments, assignment => assignment.Status == WorkOrderAssignmentStatus.Superseded);
    }

    private async Task<Guid> SeedWorkOrderAsync()
    {
        await using var dbContext = CreateContext();
        var now = DateTimeOffset.UtcNow;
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
            now: now);

        dbContext.WorkOrders.Add(workOrder);
        await dbContext.SaveChangesAsync();
        return workOrder.Id;
    }

    private DispatchDbContext CreateContext()
        => new(new DbContextOptionsBuilder<DispatchDbContext>()
            .UseNpgsql(_connectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options);
}
