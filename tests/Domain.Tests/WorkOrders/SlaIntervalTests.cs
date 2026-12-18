using DispatchService.Domain.WorkOrders;
using Xunit;

namespace Domain.Tests.WorkOrders;

/// <summary>
/// Инварианты интервала SLA: расчёт сроков и остановка.
/// </summary>
public sealed class SlaIntervalTests
{
    private static readonly DateTimeOffset StartedAt = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Start_CalculatesDeadlinesFromStartedAt()
    {
        var interval = CreateInterval(reactionMinutes: 30, resolutionMinutes: 240);

        Assert.Equal(StartedAt, interval.StartedAt);
        Assert.Equal(StartedAt.AddMinutes(30), interval.ReactionDeadline);
        Assert.Equal(StartedAt.AddMinutes(240), interval.ResolutionDeadline);
        Assert.True(interval.IsActive);
    }

    [Fact]
    public void Start_WithResolutionShorterThanReaction_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CreateInterval(reactionMinutes: 60, resolutionMinutes: 30));
    }

    [Fact]
    public void Stop_RecordsReasonAndTime()
    {
        var interval = CreateInterval();
        var stoppedAt = StartedAt.AddMinutes(15);

        interval.Stop(SlaStopReason.ManualReview, stoppedAt);

        Assert.False(interval.IsActive);
        Assert.Equal(stoppedAt, interval.StoppedAt);
        Assert.Equal(SlaStopReason.ManualReview, interval.StopReason);
    }

    [Fact]
    public void Stop_Twice_Throws()
    {
        var interval = CreateInterval();
        interval.Stop(SlaStopReason.ManualReview, StartedAt.AddMinutes(5));

        Assert.Throws<InvalidOperationException>(
            () => interval.Stop(SlaStopReason.Resolved, StartedAt.AddMinutes(10)));
    }

    [Fact]
    public void Stop_BeforeStart_Throws()
    {
        var interval = CreateInterval();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => interval.Stop(SlaStopReason.Resolved, StartedAt.AddMinutes(-1)));
    }

    [Fact]
    public void MarkReactionMet_RecordsTimeWithoutStopping()
    {
        var interval = CreateInterval();
        var metAt = StartedAt.AddMinutes(5);

        interval.MarkReactionMet(metAt);

        Assert.Equal(metAt, interval.ReactionMetAt);
        Assert.True(interval.IsActive);
        Assert.Null(interval.StoppedAt);
    }

    [Fact]
    public void MarkReactionMet_BeforeStart_Throws()
    {
        var interval = CreateInterval();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => interval.MarkReactionMet(StartedAt.AddMinutes(-1)));
    }

    [Fact]
    public void MarkReactionMet_Twice_Throws()
    {
        var interval = CreateInterval();
        interval.MarkReactionMet(StartedAt.AddMinutes(5));

        Assert.Throws<InvalidOperationException>(
            () => interval.MarkReactionMet(StartedAt.AddMinutes(6)));
    }

    [Fact]
    public void MarkReactionMet_AfterStop_Throws()
    {
        var interval = CreateInterval();
        interval.Stop(SlaStopReason.ManualReview, StartedAt.AddMinutes(5));

        Assert.Throws<InvalidOperationException>(
            () => interval.MarkReactionMet(StartedAt.AddMinutes(6)));
    }

    private static SlaInterval CreateInterval(int reactionMinutes = 60, int resolutionMinutes = 480)
        => SlaInterval.Start(
            workOrderId: Guid.CreateVersion7(),
            intervalIndex: 1,
            plan: new SlaPlan(Guid.CreateVersion7(), "Normal", reactionMinutes, resolutionMinutes),
            triggerEventId: Guid.CreateVersion7(),
            startedAt: StartedAt);
}
