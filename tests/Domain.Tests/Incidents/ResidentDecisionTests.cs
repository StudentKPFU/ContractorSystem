using IncidentService.Domain.Incidents;
using Xunit;

namespace Domain.Tests.Incidents;

/// <summary>Инварианты записанного решения жителя.</summary>
public sealed class ResidentDecisionTests
{
    private static readonly DateTimeOffset OpenedAt = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Record_Rejected_NormalizesComment()
    {
        var window = CreateWindow();
        var decidedAt = OpenedAt.AddDays(1);

        var decision = ResidentDecision.Record(
            window,
            Guid.CreateVersion7(),
            ResidentDecisionType.Rejected,
            "  Не прилегает плитка  ",
            decidedAt);

        Assert.Equal(ResidentDecisionType.Rejected, decision.Decision);
        Assert.Equal("Не прилегает плитка", decision.Comment);
        Assert.Equal(window.IncidentId, decision.IncidentId);
        Assert.Equal(window.Id, decision.ComplaintWindowId);
        Assert.Equal(decidedAt, decision.DecidedAt);
    }

    [Fact]
    public void Record_Rejected_WithoutComment_Throws()
    {
        var window = CreateWindow();

        Assert.Throws<ArgumentException>(() => ResidentDecision.Record(
            window,
            Guid.CreateVersion7(),
            ResidentDecisionType.Rejected,
            "   ",
            OpenedAt));
    }

    [Fact]
    public void Record_Rejected_CommentTooLong_Throws()
    {
        var window = CreateWindow();

        Assert.Throws<ArgumentException>(() => ResidentDecision.Record(
            window,
            Guid.CreateVersion7(),
            ResidentDecisionType.Rejected,
            new string('а', 2001),
            OpenedAt));
    }

    [Fact]
    public void Record_Confirmed_DoesNotStoreComment()
    {
        var window = CreateWindow();

        var decision = ResidentDecision.Record(
            window,
            Guid.CreateVersion7(),
            ResidentDecisionType.Confirmed,
            "не используется",
            OpenedAt);

        Assert.Equal(ResidentDecisionType.Confirmed, decision.Decision);
        Assert.Null(decision.Comment);
    }

    private static IncidentComplaintWindow CreateWindow()
        => IncidentComplaintWindow.Open(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            OpenedAt);
}
