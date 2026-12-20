using DispatchService.Domain.Reviews;
using Xunit;

namespace Domain.Tests.Reviews;

/// <summary>Проверяет жизненный цикл ручного разбора.</summary>
public sealed class ManualReviewTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Open_CreatesOpenReviewWithNormalizedText()
    {
        var workOrderId = Guid.CreateVersion7();
        var incidentId = Guid.CreateVersion7();

        var review = ManualReview.Open(
            workOrderId,
            incidentId,
            ManualReviewKind.ResidentDispute,
            "  Спор  ",
            "  Не устранено  ",
            Now);

        Assert.NotEqual(Guid.Empty, review.Id);
        Assert.Equal(workOrderId, review.WorkOrderId);
        Assert.Equal(incidentId, review.IncidentId);
        Assert.Equal(ManualReviewKind.ResidentDispute, review.Kind);
        Assert.Equal(ManualReviewStatus.Open, review.Status);
        Assert.Equal("Спор", review.Reason);
        Assert.Equal("Не устранено", review.ResidentComment);
        Assert.Null(review.Decision);
        Assert.Equal(Now, review.CreatedAt);
    }

    [Fact]
    public void Decide_ResidentDisputeRework_RecordsSameWorkOrderAsResult()
    {
        var review = Create(ManualReviewKind.ResidentDispute);
        var adminId = Guid.CreateVersion7();

        review.Decide(
            ManualReviewDecision.Rework,
            "  Работы не приняты  ",
            null,
            review.WorkOrderId,
            adminId,
            Now.AddHours(1));

        Assert.Equal(ManualReviewStatus.Decided, review.Status);
        Assert.Equal(ManualReviewDecision.Rework, review.Decision);
        Assert.Equal("Работы не приняты", review.DecisionReason);
        Assert.Equal(review.WorkOrderId, review.ResultWorkOrderId);
        Assert.Null(review.NewContractorId);
        Assert.Equal(adminId, review.DecidedBy);
        Assert.Equal(Now.AddHours(1), review.DecidedAt);
    }

    [Fact]
    public void Decide_ContractorRejectedConfirmCompletion_Throws()
    {
        var review = Create(ManualReviewKind.ContractorRejected);

        Assert.Throws<InvalidOperationException>(() => review.Decide(
            ManualReviewDecision.ConfirmCompletion,
            "Нельзя",
            null,
            null,
            Guid.CreateVersion7(),
            Now));
        Assert.Equal(ManualReviewStatus.Open, review.Status);
        Assert.Null(review.Decision);
    }

    [Fact]
    public void Decide_ReassignWithoutNewContractor_Throws()
    {
        var review = Create(ManualReviewKind.Other);

        Assert.Throws<ArgumentException>(() => review.Decide(
            ManualReviewDecision.ReassignContractor,
            "Нельзя",
            null,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Now));
        Assert.Equal(ManualReviewStatus.Open, review.Status);
    }

    [Fact]
    public void Decide_SecondTime_Throws()
    {
        var review = Create(ManualReviewKind.ResidentDispute);
        review.Decide(
            ManualReviewDecision.CancelIncident,
            "Отмена",
            null,
            null,
            Guid.CreateVersion7(),
            Now);

        Assert.Throws<InvalidOperationException>(() => review.Decide(
            ManualReviewDecision.Rework,
            "Другое",
            null,
            review.WorkOrderId,
            Guid.CreateVersion7(),
            Now));
    }

    private static ManualReview Create(ManualReviewKind kind)
        => ManualReview.Open(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            kind,
            "Причина",
            null,
            Now);
}
