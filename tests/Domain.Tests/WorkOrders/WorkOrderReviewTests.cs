using DispatchService.Domain.WorkOrders;
using Xunit;

namespace Domain.Tests.WorkOrders;

/// <summary>
/// Инварианты проверки отчёта, закрытия наряда и завершения назначения.
/// </summary>
public sealed class WorkOrderReviewTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Close_Resolved_StopsSlaAndKeepsCompletedAssignmentAsCurrent()
    {
        var workOrder = CreateWorkOrderInCompletionReview();
        var assignment = workOrder.CurrentAssignment!;
        assignment.Complete(Now.AddMinutes(4));

        workOrder.Close(WorkOrderCloseReason.Resolved, Now.AddMinutes(4));

        Assert.Equal(WorkOrderStatus.Closed, workOrder.Status);
        Assert.Equal(WorkOrderCloseReason.Resolved, workOrder.CloseReason);
        Assert.Equal(Now.AddMinutes(4), workOrder.ClosedAt);
        Assert.Equal(Now.AddMinutes(4), workOrder.ResolvedAt);
        Assert.Equal(SlaStopReason.Resolved, workOrder.SlaIntervals.Single().StopReason);
        Assert.Equal(WorkOrderAssignmentStatus.Completed, assignment.Status);
        Assert.Same(assignment, workOrder.CurrentAssignment);
    }

    [Fact]
    public void ReturnToWork_FromCompletionReview_ReturnsInProgressWithoutStoppingSla()
    {
        var workOrder = CreateWorkOrderInCompletionReview();

        workOrder.ReturnToWork(Now.AddMinutes(4));

        Assert.Equal(WorkOrderStatus.InProgress, workOrder.Status);
        Assert.NotNull(workOrder.ActiveSlaInterval);
        Assert.Null(workOrder.ClosedAt);
    }

    [Fact]
    public void WorkCompletion_AcceptAndReject_SetReviewFields()
    {
        var completion = WorkCompletion.Submit(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            leadWorkerId: null,
            note: "Готово",
            attachmentIds: [Guid.CreateVersion7()],
            submittedAt: Now);
        var reviewerId = Guid.CreateVersion7();

        completion.Accept(reviewerId, Now.AddMinutes(1));

        Assert.Equal(WorkCompletionStatus.Accepted, completion.Status);
        Assert.Equal(reviewerId, completion.ReviewedBy);
        Assert.Equal(Now.AddMinutes(1), completion.ReviewedAt);
        Assert.Null(completion.RejectionComment);

        var rejected = WorkCompletion.Submit(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            leadWorkerId: null,
            note: null,
            attachmentIds: [Guid.CreateVersion7()],
            submittedAt: Now);

        rejected.Reject(reviewerId, "  Нужен акт  ", Now.AddMinutes(2));

        Assert.Equal(WorkCompletionStatus.Rejected, rejected.Status);
        Assert.Equal("Нужен акт", rejected.RejectionComment);
        Assert.Equal(reviewerId, rejected.ReviewedBy);
    }

    [Fact]
    public void WorkCompletion_Reject_WithEmptyComment_Throws()
    {
        var completion = WorkCompletion.Submit(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            leadWorkerId: null,
            note: null,
            attachmentIds: [Guid.CreateVersion7()],
            submittedAt: Now);

        Assert.Throws<ArgumentException>(
            () => completion.Reject(Guid.CreateVersion7(), " ", Now.AddMinutes(1)));
    }

    [Fact]
    public void WorkOrderAssignment_Complete_Twice_Throws()
    {
        var assignment = WorkOrderAssignment.AssignToWorker(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Now);
        assignment.Complete(Now.AddMinutes(1));

        Assert.Equal(WorkOrderAssignmentStatus.Completed, assignment.Status);
        Assert.Equal(Now.AddMinutes(1), assignment.ClosedAt);
        Assert.Throws<InvalidOperationException>(() => assignment.Complete(Now.AddMinutes(2)));
    }

    [Fact]
    public void Assign_StoresTrimmedAddressSnapshot()
    {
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
            now: Now,
            addressText: "  Lenina 10  ");

        Assert.Equal("Lenina 10", workOrder.AddressText);
    }

    private static WorkOrder CreateWorkOrderInCompletionReview()
    {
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
            now: Now);
        workOrder.Accept(Guid.CreateVersion7(), Now);
        workOrder.AssignWorkers(
            WorkOrderAssignment.AssignToWorker(
                workOrder.Id,
                workOrder.ContractorId,
                Guid.CreateVersion7(),
                Now.AddMinutes(1)),
            Now.AddMinutes(1));
        workOrder.StartWork(Now.AddMinutes(2));
        workOrder.SubmitCompletion(
            WorkCompletion.Submit(
                workOrder.Id,
                Guid.CreateVersion7(),
                leadWorkerId: null,
                note: "Готово",
                attachmentIds: [Guid.CreateVersion7()],
                submittedAt: Now.AddMinutes(3)),
            Now.AddMinutes(3));
        return workOrder;
    }
}
