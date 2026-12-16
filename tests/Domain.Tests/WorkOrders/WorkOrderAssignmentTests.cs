using DispatchService.Domain.WorkOrders;
using Xunit;

namespace Domain.Tests.WorkOrders;

/// <summary>
/// Инварианты назначения исполнителей внутри организации.
/// </summary>
public sealed class WorkOrderAssignmentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void AssignToWorker_CreatesActiveWorkerAssignment()
    {
        var workOrderId = Guid.CreateVersion7();
        var contractorId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();

        var assignment = WorkOrderAssignment.AssignToWorker(
            workOrderId,
            contractorId,
            workerId,
            Now);

        Assert.Equal(workOrderId, assignment.WorkOrderId);
        Assert.Equal(contractorId, assignment.ContractorId);
        Assert.Equal(WorkOrderAssignmentTargetKind.Worker, assignment.TargetKind);
        Assert.Equal(WorkOrderAssignmentStatus.Assigned, assignment.Status);
        Assert.Null(assignment.TeamId);
        var worker = Assert.Single(assignment.Workers);
        Assert.Equal(workerId, worker.WorkerId);
        Assert.Equal(WorkOrderWorkerRole.Worker, worker.Role);
        Assert.True(assignment.IsActive);
    }

    [Fact]
    public void AssignToTeamMembers_SetsLeadAndWorkerRoles()
    {
        var leadWorkerId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();
        var teamId = Guid.CreateVersion7();

        var assignment = WorkOrderAssignment.AssignToTeamMembers(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            teamId,
            [leadWorkerId, workerId],
            leadWorkerId,
            Now);

        Assert.Equal(WorkOrderAssignmentTargetKind.TeamMembers, assignment.TargetKind);
        Assert.Equal(teamId, assignment.TeamId);
        Assert.Equal(
            WorkOrderWorkerRole.LeadWorker,
            assignment.Workers.Single(worker => worker.WorkerId == leadWorkerId).Role);
        Assert.Equal(
            WorkOrderWorkerRole.Worker,
            assignment.Workers.Single(worker => worker.WorkerId == workerId).Role);
    }

    [Fact]
    public void AssignToWholeCrew_SetsForemanRoleIncludingForemanInWorkers()
    {
        var foremanId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();

        var assignment = WorkOrderAssignment.AssignToWholeCrew(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            foremanId,
            [foremanId, workerId],
            Now);

        Assert.Equal(WorkOrderAssignmentTargetKind.WholeCrew, assignment.TargetKind);
        Assert.Equal(
            WorkOrderWorkerRole.Foreman,
            assignment.Workers.Single(worker => worker.WorkerId == foremanId).Role);
        Assert.Equal(
            WorkOrderWorkerRole.Worker,
            assignment.Workers.Single(worker => worker.WorkerId == workerId).Role);
    }

    [Fact]
    public void AssignToTeamMembers_WithoutLeadInWorkers_Throws()
    {
        Assert.Throws<ArgumentException>(() => WorkOrderAssignment.AssignToTeamMembers(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            [Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Now));
    }

    [Fact]
    public void AssignToTeamMembers_WithDuplicateWorkers_Throws()
    {
        var workerId = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() => WorkOrderAssignment.AssignToTeamMembers(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            [workerId, workerId],
            workerId,
            Now));
    }

    [Fact]
    public void AssignWorkers_AfterAccept_AddsActiveAssignmentAndIncrementsVersion()
    {
        var workOrder = CreateAcceptedWorkOrder();
        var assignment = WorkOrderAssignment.AssignToWorker(
            workOrder.Id,
            workOrder.ContractorId,
            Guid.CreateVersion7(),
            Now.AddMinutes(1));

        workOrder.AssignWorkers(assignment, Now.AddMinutes(1));

        Assert.Equal(WorkOrderStatus.Accepted, workOrder.Status);
        Assert.Same(assignment, workOrder.CurrentAssignment);
        Assert.Equal(Now.AddMinutes(1), workOrder.UpdatedAt);
        Assert.Equal(2, workOrder.Version);
    }

    [Fact]
    public void AssignWorkers_BeforeAccept_Throws()
    {
        var workOrder = CreateWorkOrder();
        var assignment = WorkOrderAssignment.AssignToWorker(
            workOrder.Id,
            workOrder.ContractorId,
            Guid.CreateVersion7(),
            Now);

        Assert.Throws<InvalidOperationException>(() => workOrder.AssignWorkers(assignment, Now));
    }

    [Fact]
    public void AssignWorkers_Twice_Throws()
    {
        var workOrder = CreateAcceptedWorkOrder();
        workOrder.AssignWorkers(
            WorkOrderAssignment.AssignToWorker(
                workOrder.Id,
                workOrder.ContractorId,
                Guid.CreateVersion7(),
                Now),
            Now);

        Assert.Throws<InvalidOperationException>(() => workOrder.AssignWorkers(
            WorkOrderAssignment.AssignToWorker(
                workOrder.Id,
                workOrder.ContractorId,
                Guid.CreateVersion7(),
                Now.AddMinutes(1)),
            Now.AddMinutes(1)));
    }

    private static WorkOrder CreateWorkOrder()
        => WorkOrder.Assign(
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

    private static WorkOrder CreateAcceptedWorkOrder()
    {
        var workOrder = CreateWorkOrder();
        workOrder.Accept(Guid.CreateVersion7(), Now);
        return workOrder;
    }
}
