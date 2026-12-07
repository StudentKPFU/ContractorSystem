using DispatchService.Domain.WorkOrders;
using Xunit;

namespace Domain.Tests.WorkOrders;

/// <summary>
/// Инварианты наряда и его связи с инцидентом.
/// </summary>
public sealed class WorkOrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Assign_SetsAssignedStatusAndInitialVersions()
    {
        var workOrder = CreateWorkOrder();

        Assert.Equal(WorkOrderStatus.Assigned, workOrder.Status);
        Assert.Equal(1, workOrder.AssignmentVersion);
        Assert.Equal(1, workOrder.ProjectionVersion);
        Assert.Equal(Now, workOrder.CreatedAt);
        Assert.Equal(Now, workOrder.UpdatedAt);
        Assert.Equal(Now, workOrder.AssignedAt);
        Assert.NotEqual(Guid.Empty, workOrder.Id);
    }

    [Fact]
    public void Assign_CopiesSnapshotOfIncident()
    {
        var incidentId = Guid.CreateVersion7();
        var assetId = Guid.CreateVersion7();
        var contractorId = Guid.CreateVersion7();

        var workOrder = WorkOrder.Assign(
            primaryIncidentId: incidentId,
            categoryCode: "HEATING",
            assetId: assetId,
            latitude: 55.75,
            longitude: 37.61,
            contractorId: contractorId,
            projectionVersion: 3,
            now: Now);

        Assert.Equal(incidentId, workOrder.PrimaryIncidentId);
        Assert.Equal("HEATING", workOrder.CategoryCode);
        Assert.Equal(assetId, workOrder.AssetId);
        Assert.Equal(55.75, workOrder.Latitude);
        Assert.Equal(37.61, workOrder.Longitude);
        Assert.Equal(contractorId, workOrder.ContractorId);
        Assert.Equal(3, workOrder.ProjectionVersion);
        Assert.NotEqual(incidentId, workOrder.Id);
    }

    [Fact]
    public void Assign_WithoutContractor_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateWorkOrder(contractorId: Guid.Empty));
    }

    [Fact]
    public void Assign_WithoutIncident_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateWorkOrder(incidentId: Guid.Empty));
    }

    [Fact]
    public void Assign_WithoutCategory_Throws()
    {
        Assert.Throws<ArgumentException>(() => CreateWorkOrder(categoryCode: " "));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Assign_WithInvalidProjectionVersion_Throws(long projectionVersion)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateWorkOrder(projectionVersion: projectionVersion));
    }

    [Theory]
    [InlineData(91.0, 37.61)]
    [InlineData(55.75, 181.0)]
    public void Assign_WithOutOfRangeCoordinates_Throws(double latitude, double longitude)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CreateWorkOrder(latitude: latitude, longitude: longitude));
    }

    [Fact]
    public void LinkPrimary_CreatesPrimaryLinkWithIncidentSnapshot()
    {
        var workOrder = CreateWorkOrder();
        var incidentId = Guid.CreateVersion7();
        var assetId = Guid.CreateVersion7();

        var link = WorkOrderIncident.LinkPrimary(
            workOrderId: workOrder.Id,
            incidentId: incidentId,
            incidentCategory: "WATER",
            incidentLatitude: 55.75,
            incidentLongitude: 37.61,
            incidentAssetId: assetId,
            incidentRegisteredAt: Now.AddMinutes(-5),
            now: Now);

        Assert.Equal(workOrder.Id, link.WorkOrderId);
        Assert.Equal(incidentId, link.IncidentId);
        Assert.Equal("WATER", link.IncidentCategory);
        Assert.Equal(55.75, link.IncidentLatitude);
        Assert.Equal(37.61, link.IncidentLongitude);
        Assert.Equal(assetId, link.IncidentAssetId);
        Assert.Equal(Now.AddMinutes(-5), link.IncidentRegisteredAt);
        Assert.Equal(WorkOrderIncidentLinkType.Primary, link.LinkType);
        Assert.Equal(WorkOrderIncidentLinkedBy.System, link.LinkedBy);
        Assert.Null(link.LinkReason);
        Assert.Equal(Now, link.LinkedAt);
    }

    [Fact]
    public void LinkPrimary_WithoutCategory_Throws()
    {
        Assert.Throws<ArgumentException>(() => WorkOrderIncident.LinkPrimary(
            workOrderId: Guid.CreateVersion7(),
            incidentId: Guid.CreateVersion7(),
            incidentCategory: " ",
            incidentLatitude: 55.75,
            incidentLongitude: 37.61,
            incidentAssetId: null,
            incidentRegisteredAt: Now,
            now: Now));
    }

    private static WorkOrder CreateWorkOrder(
        Guid? incidentId = null,
        Guid? contractorId = null,
        string categoryCode = "WATER",
        double latitude = 55.75,
        double longitude = 37.61,
        long projectionVersion = 1)
        => WorkOrder.Assign(
            primaryIncidentId: incidentId ?? Guid.CreateVersion7(),
            categoryCode: categoryCode,
            assetId: null,
            latitude: latitude,
            longitude: longitude,
            contractorId: contractorId ?? Guid.CreateVersion7(),
            projectionVersion: projectionVersion,
            now: Now);
}
