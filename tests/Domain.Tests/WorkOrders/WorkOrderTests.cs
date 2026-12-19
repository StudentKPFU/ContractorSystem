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
        Assert.Equal("PERM", workOrder.CityCode);
        Assert.Single(workOrder.SlaIntervals);
        Assert.NotNull(workOrder.ActiveSlaInterval);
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
            cityCode: "PERM",
            assetId: assetId,
            latitude: 55.75,
            longitude: 37.61,
            contractorId: contractorId,
            projectionVersion: 3,
            slaPlan: CreatePlan(),
            triggerEventId: Guid.CreateVersion7(),
            now: Now);

        Assert.Equal(incidentId, workOrder.PrimaryIncidentId);
        Assert.Equal("HEATING", workOrder.CategoryCode);
        Assert.Equal(assetId, workOrder.AssetId);
        Assert.Equal(55.75, workOrder.Latitude);
        Assert.Equal(37.61, workOrder.Longitude);
        Assert.Equal(contractorId, workOrder.ContractorId);
        Assert.Equal(3, workOrder.ProjectionVersion);
        Assert.Equal("PERM", workOrder.CityCode);
        Assert.NotEqual(incidentId, workOrder.Id);
    }

    [Fact]
    public void Assign_StartsInitialSlaInterval()
    {
        var triggerEventId = Guid.CreateVersion7();
        var plan = CreatePlan();

        var workOrder = WorkOrder.Assign(
            primaryIncidentId: Guid.CreateVersion7(),
            categoryCode: "WATER",
            cityCode: "PERM",
            assetId: null,
            latitude: 55.75,
            longitude: 37.61,
            contractorId: Guid.CreateVersion7(),
            projectionVersion: 1,
            slaPlan: plan,
            triggerEventId: triggerEventId,
            now: Now);

        var interval = Assert.Single(workOrder.SlaIntervals);

        Assert.Same(interval, workOrder.ActiveSlaInterval);
        Assert.Equal(1, interval.IntervalIndex);
        Assert.Equal(plan.SlaRuleId, interval.SlaRuleId);
        Assert.Equal("Normal", interval.Priority);
        Assert.Equal(triggerEventId, interval.TriggerEventId);
        Assert.Equal(Now, interval.StartedAt);
        Assert.Equal(Now.AddMinutes(60), interval.ReactionDeadline);
        Assert.Equal(Now.AddMinutes(480), interval.ResolutionDeadline);
        Assert.Null(interval.StoppedAt);
        Assert.Null(interval.StopReason);
    }

    [Fact]
    public void CreateForManualReview_StoresReasonWithoutSlaInterval()
    {
        var workOrder = WorkOrder.CreateForManualReview(
            primaryIncidentId: Guid.CreateVersion7(),
            categoryCode: "WATER",
            cityCode: null,
            assetId: null,
            latitude: 55.75,
            longitude: 37.61,
            projectionVersion: 1,
            reason: "Нет ответственного объекта.",
            now: Now);

        Assert.Equal(WorkOrderStatus.ManualReview, workOrder.Status);
        Assert.Null(workOrder.CityCode);
        Assert.Equal("Нет ответственного объекта.", workOrder.ManualReviewReason);
        Assert.Empty(workOrder.SlaIntervals);
        Assert.Null(workOrder.ActiveSlaInterval);
    }

    [Fact]
    public void Accept_ChangesStatusAndKeepsSlaActive()
    {
        var workOrder = CreateWorkOrder();
        var actorId = Guid.CreateVersion7();
        var acceptedAt = Now.AddMinutes(5);

        workOrder.Accept(actorId, acceptedAt);

        Assert.Equal(WorkOrderStatus.Accepted, workOrder.Status);
        Assert.Equal(acceptedAt, workOrder.AcceptedAt);
        Assert.Equal(actorId, workOrder.AcceptedBy);
        Assert.Equal(acceptedAt, workOrder.UpdatedAt);
        Assert.Equal(1, workOrder.Version);
        Assert.NotNull(workOrder.ActiveSlaInterval);
        Assert.True(workOrder.ActiveSlaInterval!.IsActive);
        Assert.Null(workOrder.ActiveSlaInterval.StoppedAt);
        Assert.Equal(acceptedAt, workOrder.ActiveSlaInterval.ReactionMetAt);
    }

    [Fact]
    public void RejectByContractor_StopsSlaAndMovesToManualReview()
    {
        var workOrder = CreateWorkOrder();
        var actorId = Guid.CreateVersion7();
        var rejectedAt = Now.AddMinutes(10);

        workOrder.RejectByContractor(actorId, "Не наш профиль.", rejectedAt);

        Assert.Equal(WorkOrderStatus.ManualReview, workOrder.Status);
        Assert.Equal(rejectedAt, workOrder.RejectedAt);
        Assert.Equal(actorId, workOrder.RejectedBy);
        Assert.Equal("Не наш профиль.", workOrder.RejectionReason);
        Assert.Null(workOrder.ManualReviewReason);
        Assert.Equal(rejectedAt, workOrder.UpdatedAt);
        Assert.Equal(1, workOrder.Version);
        var interval = Assert.Single(workOrder.SlaIntervals);
        Assert.False(interval.IsActive);
        Assert.Equal(rejectedAt, interval.StoppedAt);
        Assert.Equal(SlaStopReason.ManualReview, interval.StopReason);
        Assert.Null(interval.ReactionMetAt);
    }

    [Fact]
    public void Accept_AfterReject_Throws()
    {
        var workOrder = CreateWorkOrder();
        workOrder.RejectByContractor(Guid.CreateVersion7(), "Причина", Now.AddMinutes(1));

        Assert.Throws<InvalidOperationException>(
            () => workOrder.Accept(Guid.CreateVersion7(), Now.AddMinutes(2)));
    }

    [Fact]
    public void Accept_Twice_Throws()
    {
        var workOrder = CreateWorkOrder();
        workOrder.Accept(Guid.CreateVersion7(), Now.AddMinutes(1));

        Assert.Throws<InvalidOperationException>(
            () => workOrder.Accept(Guid.CreateVersion7(), Now.AddMinutes(2)));
    }

    [Fact]
    public void RejectByContractor_Twice_Throws()
    {
        var workOrder = CreateWorkOrder();
        workOrder.RejectByContractor(Guid.CreateVersion7(), "Причина", Now.AddMinutes(1));

        Assert.Throws<InvalidOperationException>(
            () => workOrder.RejectByContractor(Guid.CreateVersion7(), "Другая причина", Now.AddMinutes(2)));
    }

    [Fact]
    public void RejectByContractor_WithoutReason_Throws()
    {
        var workOrder = CreateWorkOrder();

        Assert.Throws<ArgumentException>(
            () => workOrder.RejectByContractor(Guid.CreateVersion7(), " ", Now));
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

    [Fact]
    public void LinkPrimary_StoresIncidentAddressSnapshot()
    {
        var link = WorkOrderIncident.LinkPrimary(
            workOrderId: Guid.CreateVersion7(),
            incidentId: Guid.CreateVersion7(),
            incidentCategory: "WATER",
            incidentLatitude: 55.75,
            incidentLongitude: 37.61,
            incidentAssetId: null,
            incidentRegisteredAt: Now,
            now: Now,
            incidentAddressText: "  Ленина 10  ");

        Assert.Equal("Ленина 10", link.IncidentAddressText);
    }

    [Fact]
    public void LinkDuplicate_CreatesDuplicateLinkWithIncidentSnapshotAndReason()
    {
        var workOrder = CreateWorkOrder();
        var incidentId = Guid.CreateVersion7();
        var assetId = Guid.CreateVersion7();

        var link = WorkOrderIncident.LinkDuplicate(
            workOrderId: workOrder.Id,
            incidentId: incidentId,
            incidentCategory: "WATER",
            incidentLatitude: 55.75,
            incidentLongitude: 37.61,
            incidentAssetId: assetId,
            incidentRegisteredAt: Now.AddMinutes(-5),
            reason: "  Совпадение по расстоянию  ",
            now: Now);

        Assert.Equal(workOrder.Id, link.WorkOrderId);
        Assert.Equal(incidentId, link.IncidentId);
        Assert.Equal("WATER", link.IncidentCategory);
        Assert.Equal(55.75, link.IncidentLatitude);
        Assert.Equal(37.61, link.IncidentLongitude);
        Assert.Equal(assetId, link.IncidentAssetId);
        Assert.Equal(Now.AddMinutes(-5), link.IncidentRegisteredAt);
        Assert.Equal(WorkOrderIncidentLinkType.Duplicate, link.LinkType);
        Assert.Equal(WorkOrderIncidentLinkedBy.System, link.LinkedBy);
        Assert.Equal("Совпадение по расстоянию", link.LinkReason);
        Assert.Equal(Now, link.LinkedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void LinkDuplicate_WithoutReason_Throws(string reason)
    {
        Assert.Throws<ArgumentException>(() => WorkOrderIncident.LinkDuplicate(
            workOrderId: Guid.CreateVersion7(),
            incidentId: Guid.CreateVersion7(),
            incidentCategory: "WATER",
            incidentLatitude: 55.75,
            incidentLongitude: 37.61,
            incidentAssetId: null,
            incidentRegisteredAt: Now,
            reason: reason,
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
            cityCode: "PERM",
            assetId: null,
            latitude: latitude,
            longitude: longitude,
            contractorId: contractorId ?? Guid.CreateVersion7(),
            projectionVersion: projectionVersion,
            slaPlan: CreatePlan(),
            triggerEventId: Guid.CreateVersion7(),
            now: Now);

    private static SlaPlan CreatePlan()
        => new(
            SlaRuleId: Guid.CreateVersion7(),
            Priority: "Normal",
            ReactionMinutes: 60,
            ResolutionMinutes: 480);
}
