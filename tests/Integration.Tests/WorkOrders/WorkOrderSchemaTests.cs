using DispatchService.Domain.WorkOrders;
using DispatchService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Integration.Tests.WorkOrders;

/// <summary>
/// Проверяет, что миграция создаёт таблицы наряда и связи, а сущности читаются обратно.
/// </summary>
/// <remarks>
/// База общая с другими тестами Dispatch, поэтому проверки идут по уникальным идентификаторам,
/// без очистки таблиц.
/// </remarks>
[Collection(PostgresCollection.Name)]
public sealed class WorkOrderSchemaTests(PostgresFixture postgres) : IAsyncLifetime
{
    private DispatchDbContext _dbContext = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _dbContext = CreateContext();
        await _dbContext.Database.MigrateAsync();
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
    }

    [Fact]
    public async Task Migrate_IsIdempotent()
    {
        await _dbContext.Database.MigrateAsync();
        await _dbContext.Database.MigrateAsync();
    }

    [Fact]
    public async Task WorkOrder_RoundTripsWithLinkAndSnapshot()
    {
        var now = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        var incidentId = Guid.CreateVersion7();
        var contractorId = Guid.CreateVersion7();

        var workOrder = WorkOrder.Assign(
            primaryIncidentId: incidentId,
            categoryCode: "WATER",
            cityCode: "PERM",
            assetId: null,
            latitude: 55.75,
            longitude: 37.61,
            contractorId: contractorId,
            projectionVersion: 1,
            slaPlan: new SlaPlan(
                SlaRuleId: Guid.CreateVersion7(),
                Priority: "Normal",
                ReactionMinutes: 60,
                ResolutionMinutes: 480),
            triggerEventId: Guid.CreateVersion7(),
            now: now);

        var link = WorkOrderIncident.LinkPrimary(
            workOrderId: workOrder.Id,
            incidentId: incidentId,
            incidentCategory: "WATER",
            incidentLatitude: 55.75,
            incidentLongitude: 37.61,
            incidentAssetId: null,
            incidentRegisteredAt: now.AddMinutes(-5),
            now: now);

        _dbContext.WorkOrders.Add(workOrder);
        _dbContext.WorkOrderIncidents.Add(link);
        await _dbContext.SaveChangesAsync();

        _dbContext.ChangeTracker.Clear();

        var storedWorkOrder = await _dbContext.WorkOrders
            .AsNoTracking()
            .Include(item => item.SlaIntervals)
            .SingleAsync(item => item.Id == workOrder.Id);

        Assert.Equal(incidentId, storedWorkOrder.PrimaryIncidentId);
        Assert.Equal("WATER", storedWorkOrder.CategoryCode);
        Assert.Equal(contractorId, storedWorkOrder.ContractorId);
        Assert.Equal(WorkOrderStatus.Assigned, storedWorkOrder.Status);
        Assert.Equal("PERM", storedWorkOrder.CityCode);
        Assert.Equal(1, storedWorkOrder.ProjectionVersion);
        Assert.Equal(1, storedWorkOrder.AssignmentVersion);
        Assert.Equal(now, storedWorkOrder.AssignedAt);
        Assert.Single(storedWorkOrder.SlaIntervals);
        Assert.Equal(now.AddMinutes(60), storedWorkOrder.ActiveSlaInterval!.ReactionDeadline);

        var storedLink = await _dbContext.WorkOrderIncidents
            .AsNoTracking()
            .SingleAsync(item => item.WorkOrderId == workOrder.Id);

        Assert.Equal(incidentId, storedLink.IncidentId);
        Assert.Equal("WATER", storedLink.IncidentCategory);
        Assert.Equal(WorkOrderIncidentLinkType.Primary, storedLink.LinkType);
        Assert.Equal(WorkOrderIncidentLinkedBy.System, storedLink.LinkedBy);
        Assert.Equal(now.AddMinutes(-5), storedLink.IncidentRegisteredAt);
    }

    private DispatchDbContext CreateContext()
        => new(new DbContextOptionsBuilder<DispatchDbContext>()
            .UseNpgsql(postgres.ConnectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options);
}
