using DispatchService.Domain.WorkOrders;
using Xunit;

namespace Domain.Tests.WorkOrders;

/// <summary>
/// Правила фиксации нарушения SLA: выбор срока, границы и снапшот.
/// </summary>
public sealed class SlaViolationTests
{
    private static readonly DateTimeOffset StartedAt = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Detect_BeforeReactionDeadline_ReturnsNull()
    {
        var interval = CreateInterval();

        var violation = SlaViolation.TryDetect(interval, Guid.CreateVersion7(), StartedAt.AddMinutes(10));

        Assert.Null(violation);
    }

    [Fact]
    public void Detect_AtReactionDeadline_ReturnsNull()
    {
        var interval = CreateInterval();

        var violation = SlaViolation.TryDetect(interval, Guid.CreateVersion7(), interval.ReactionDeadline);

        Assert.Null(violation);
    }

    [Fact]
    public void Detect_ReactionMissed_ReturnsReactionSnapshot()
    {
        var interval = CreateInterval();
        var contractorId = Guid.CreateVersion7();
        var detectedAt = StartedAt.AddMinutes(12);

        var violation = SlaViolation.TryDetect(interval, contractorId, detectedAt);

        var result = Assert.IsType<SlaViolation>(violation);
        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal(interval.Id, result.SlaIntervalId);
        Assert.Equal(interval.WorkOrderId, result.WorkOrderId);
        Assert.Equal(contractorId, result.ContractorId);
        Assert.Equal(SlaBreachType.Reaction, result.BreachType);
        Assert.Equal(interval.ReactionDeadline, result.DeadlineAt);
        Assert.Equal(detectedAt, result.DetectedAt);
        Assert.Equal(2, result.OverdueMinutes);
    }

    [Fact]
    public void Detect_ReactionAcceptedOnTime_ResolutionMissed_ReturnsResolution()
    {
        var interval = CreateInterval();
        interval.MarkReactionMet(StartedAt.AddMinutes(5));
        var detectedAt = StartedAt.AddMinutes(70);

        var violation = SlaViolation.TryDetect(interval, Guid.CreateVersion7(), detectedAt);

        var result = Assert.IsType<SlaViolation>(violation);
        Assert.Equal(SlaBreachType.Resolution, result.BreachType);
        Assert.Equal(interval.ResolutionDeadline, result.DeadlineAt);
        Assert.Equal(10, result.OverdueMinutes);
    }

    [Fact]
    public void Detect_ReactionAcceptedLate_ReportsReactionEvenAfterResolutionDeadline()
    {
        var interval = CreateInterval();
        interval.MarkReactionMet(StartedAt.AddMinutes(12));

        var violation = SlaViolation.TryDetect(
            interval,
            Guid.CreateVersion7(),
            StartedAt.AddMinutes(70));

        var result = Assert.IsType<SlaViolation>(violation);
        Assert.Equal(SlaBreachType.Reaction, result.BreachType);
        Assert.Equal(interval.ReactionDeadline, result.DeadlineAt);
    }

    [Fact]
    public void Detect_StoppedBeforeReactionDeadline_ReturnsNull()
    {
        var interval = CreateInterval();
        interval.Stop(SlaStopReason.ManualReview, StartedAt.AddMinutes(5));

        var violation = SlaViolation.TryDetect(
            interval,
            Guid.CreateVersion7(),
            StartedAt.AddMinutes(20));

        Assert.Null(violation);
    }

    [Fact]
    public void Detect_StoppedAtReactionDeadline_ReturnsNull()
    {
        var interval = CreateInterval();
        interval.Stop(SlaStopReason.ManualReview, interval.ReactionDeadline);

        var violation = SlaViolation.TryDetect(
            interval,
            Guid.CreateVersion7(),
            StartedAt.AddMinutes(20));

        Assert.Null(violation);
    }

    [Fact]
    public void Detect_RejectedAfterReactionDeadline_ReturnsReaction()
    {
        var interval = CreateInterval();
        interval.Stop(SlaStopReason.ManualReview, StartedAt.AddMinutes(12));

        var violation = SlaViolation.TryDetect(
            interval,
            Guid.CreateVersion7(),
            StartedAt.AddMinutes(70));

        var result = Assert.IsType<SlaViolation>(violation);
        Assert.Equal(SlaBreachType.Reaction, result.BreachType);
    }

    [Fact]
    public void Detect_ReactionOnTimeAndStoppedBeforeResolutionDeadline_ReturnsNull()
    {
        var interval = CreateInterval();
        interval.MarkReactionMet(StartedAt.AddMinutes(5));
        interval.Stop(SlaStopReason.Resolved, StartedAt.AddMinutes(50));

        var violation = SlaViolation.TryDetect(
            interval,
            Guid.CreateVersion7(),
            StartedAt.AddMinutes(70));

        Assert.Null(violation);
    }

    [Fact]
    public void Detect_StoppedAfterResolutionDeadline_ReturnsResolution()
    {
        var interval = CreateInterval();
        interval.MarkReactionMet(StartedAt.AddMinutes(5));
        interval.Stop(SlaStopReason.Resolved, StartedAt.AddMinutes(65));

        var violation = SlaViolation.TryDetect(
            interval,
            Guid.CreateVersion7(),
            StartedAt.AddMinutes(70));

        var result = Assert.IsType<SlaViolation>(violation);
        Assert.Equal(SlaBreachType.Resolution, result.BreachType);
    }

    [Fact]
    public void Detect_OverdueMinutes_FloorsPartialMinute()
    {
        var interval = CreateInterval();
        interval.MarkReactionMet(StartedAt.AddMinutes(5));

        var violation = SlaViolation.TryDetect(
            interval,
            Guid.CreateVersion7(),
            interval.ResolutionDeadline.AddSeconds(90));

        Assert.Equal(1, Assert.IsType<SlaViolation>(violation).OverdueMinutes);
    }

    private static SlaInterval CreateInterval()
        => SlaInterval.Start(
            workOrderId: Guid.CreateVersion7(),
            intervalIndex: 1,
            plan: new SlaPlan(Guid.CreateVersion7(), "Normal", ReactionMinutes: 10, ResolutionMinutes: 60),
            triggerEventId: Guid.CreateVersion7(),
            startedAt: StartedAt);
}
