using DispatchService.Domain.WorkOrders;
using Xunit;

namespace Domain.Tests.WorkOrders;

/// <summary>
/// Инварианты переназначения состава исполнителей.
/// </summary>
public sealed class WorkOrderReassignmentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SupersedeCurrentAssignment_ClosesOldAndKeepsHistory()
    {
        var workOrder = CreateAcceptedWorkOrder();
        var first = CreateWorkerAssignment(workOrder, Now.AddMinutes(1));
        workOrder.AssignWorkers(first, Now.AddMinutes(1));

        var superseded = workOrder.SupersedeCurrentAssignment(Now.AddMinutes(2));

        Assert.Same(first, superseded);
        Assert.Equal(WorkOrderAssignmentStatus.Superseded, first.Status);
        Assert.Equal(Now.AddMinutes(2), first.ClosedAt);
        Assert.Null(workOrder.CurrentAssignment);
        Assert.Equal(3, workOrder.Version);
    }

    [Fact]
    public void AddReplacementAssignment_AfterSupersede_AddsNewCurrentAssignment()
    {
        var workOrder = CreateAcceptedWorkOrder();
        var first = CreateWorkerAssignment(workOrder, Now.AddMinutes(1));
        workOrder.AssignWorkers(first, Now.AddMinutes(1));
        workOrder.SupersedeCurrentAssignment(Now.AddMinutes(2));
        var replacement = CreateWorkerAssignment(workOrder, Now.AddMinutes(2));

        workOrder.AddReplacementAssignment(replacement);

        Assert.Same(replacement, workOrder.CurrentAssignment);
        Assert.Equal(3, workOrder.Version);
        Assert.Equal(1, workOrder.AssignmentVersion);
        Assert.Contains(first, workOrder.Assignments);
        Assert.Contains(replacement, workOrder.Assignments);
    }

    [Fact]
    public void AddReplacementAssignment_WhileActiveAssignmentExists_Throws()
    {
        var workOrder = CreateAcceptedWorkOrder();
        var first = CreateWorkerAssignment(workOrder, Now.AddMinutes(1));
        workOrder.AssignWorkers(first, Now.AddMinutes(1));
        var replacement = CreateWorkerAssignment(workOrder, Now.AddMinutes(2));

        Assert.Throws<InvalidOperationException>(
            () => workOrder.AddReplacementAssignment(replacement));
    }

    [Fact]
    public void SupersedeCurrentAssignment_WithoutActiveAssignment_Throws()
    {
        var workOrder = CreateAcceptedWorkOrder();

        Assert.Throws<InvalidOperationException>(
            () => workOrder.SupersedeCurrentAssignment(Now.AddMinutes(1)));
    }

    [Fact]
    public void SupersedeCurrentAssignment_InAssignedStatus_Throws()
    {
        var workOrder = CreateWorkOrder();

        Assert.Throws<InvalidOperationException>(
            () => workOrder.SupersedeCurrentAssignment(Now.AddMinutes(1)));
    }

    private static WorkOrder CreateAcceptedWorkOrder()
    {
        var workOrder = CreateWorkOrder();
        workOrder.Accept(Guid.CreateVersion7(), Now);
        return workOrder;
    }

    private static WorkOrder CreateWorkOrder()
    {
        return WorkOrder.Assign(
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
            now: Now);
    }

    private static WorkOrderAssignment CreateWorkerAssignment(
        WorkOrder workOrder,
        DateTimeOffset assignedAt)
        => WorkOrderAssignment.AssignToWorker(
            workOrder.Id,
            workOrder.ContractorId,
            Guid.CreateVersion7(),
            assignedAt);
}
