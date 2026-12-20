using DispatchService.Domain.WorkOrders;
using Xunit;

namespace Domain.Tests.WorkOrders;

/// <summary>
/// Инварианты начала работ и отчёта о выполнении.
/// </summary>
public sealed class WorkOrderExecutionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void StartWork_TransitionsAcceptedToInProgressAndKeepsAssignment()
    {
        var workOrder = CreateWorkOrderWithAssignment();

        workOrder.StartWork(Now.AddMinutes(2));

        Assert.Equal(WorkOrderStatus.InProgress, workOrder.Status);
        Assert.Equal(3, workOrder.Version);
        Assert.NotNull(workOrder.CurrentAssignment);
        Assert.NotNull(workOrder.ActiveSlaInterval);
    }

    [Fact]
    public void StartWork_WithoutAssignment_Throws()
    {
        var workOrder = CreateAcceptedWorkOrder();

        Assert.Throws<InvalidOperationException>(() => workOrder.StartWork(Now.AddMinutes(1)));
    }

    [Fact]
    public void StartWork_AlreadyInProgress_Throws()
    {
        var workOrder = CreateWorkOrderWithAssignment();
        workOrder.StartWork(Now.AddMinutes(2));

        Assert.Throws<InvalidOperationException>(() => workOrder.StartWork(Now.AddMinutes(3)));
    }

    [Fact]
    public void SubmitCompletion_TransitionsInProgressToCompletionReview()
    {
        var workOrder = CreateWorkOrderWithAssignment();
        workOrder.StartWork(Now.AddMinutes(2));
        var completion = WorkCompletion.Submit(
            workOrder.Id,
            Guid.CreateVersion7(),
            leadWorkerId: null,
            note: "  Готово  ",
            attachmentIds: [Guid.CreateVersion7(), Guid.CreateVersion7()],
            submittedAt: Now.AddMinutes(3));

        workOrder.SubmitCompletion(completion, Now.AddMinutes(3));

        Assert.Equal(WorkOrderStatus.CompletionReview, workOrder.Status);
        Assert.Equal(4, workOrder.Version);
        Assert.Same(completion, workOrder.LatestCompletion);
        Assert.Equal("Готово", completion.Note);
        Assert.Equal(2, completion.AttachmentIds.Count);
    }

    [Fact]
    public void SubmitCompletion_BeforeStart_Throws()
    {
        var workOrder = CreateWorkOrderWithAssignment();
        var completion = WorkCompletion.Submit(
            workOrder.Id,
            Guid.CreateVersion7(),
            leadWorkerId: null,
            note: null,
            attachmentIds: [Guid.CreateVersion7()],
            submittedAt: Now.AddMinutes(2));

        Assert.Throws<InvalidOperationException>(
            () => workOrder.SubmitCompletion(completion, Now.AddMinutes(2)));
    }

    [Fact]
    public void WorkCompletion_WithoutAttachments_Throws()
    {
        Assert.Throws<ArgumentException>(() => WorkCompletion.Submit(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            leadWorkerId: null,
            note: null,
            attachmentIds: [],
            submittedAt: Now));
    }

    [Fact]
    public void WorkCompletion_WithDuplicateAttachments_Throws()
    {
        var attachmentId = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() => WorkCompletion.Submit(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            leadWorkerId: null,
            note: null,
            attachmentIds: [attachmentId, attachmentId],
            submittedAt: Now));
    }

    [Fact]
    public void WorkCompletion_WithTooManyAttachments_Throws()
    {
        var attachmentIds = Enumerable.Range(0, WorkCompletion.MaxAttachments + 1)
            .Select(_ => Guid.CreateVersion7())
            .ToArray();

        Assert.Throws<ArgumentException>(() => WorkCompletion.Submit(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            leadWorkerId: null,
            note: null,
            attachmentIds: attachmentIds,
            submittedAt: Now));
    }

    [Fact]
    public void WorkCompletion_MatchesSubmission_NormalizesNoteAndAttachmentOrder()
    {
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();
        var completion = WorkCompletion.Submit(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            leadWorkerId: Guid.CreateVersion7(),
            note: "  Готово  ",
            attachmentIds: [second, first],
            submittedAt: Now);

        Assert.True(completion.MatchesSubmission(
            completion.SubmittedBy,
            completion.LeadWorkerId,
            "Готово",
            [first, second]));
        Assert.False(completion.MatchesSubmission(
            completion.SubmittedBy,
            completion.LeadWorkerId,
            "Другое",
            [first, second]));
    }

    private static WorkOrder CreateWorkOrderWithAssignment()
    {
        var workOrder = CreateAcceptedWorkOrder();
        workOrder.AssignWorkers(
            WorkOrderAssignment.AssignToWorker(
                workOrder.Id,
                workOrder.ContractorId,
                Guid.CreateVersion7(),
                Now.AddMinutes(1)),
            Now.AddMinutes(1));
        return workOrder;
    }

    private static WorkOrder CreateAcceptedWorkOrder()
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
        return workOrder;
    }
}
