using NSIService.Domain.Catalog;
using NSIService.Domain.Sla;
using Xunit;

namespace Domain.Tests.Nsi;

/// <summary>
/// Инварианты норматива SLA: сроки положительные, устранение не раньше реакции.
/// </summary>
public sealed class SlaRuleTests
{
    private static readonly DateTimeOffset From = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_KeepsDeadlines()
    {
        var rule = SlaRule.Create(Guid.CreateVersion7(), "WATER", "PERM", IncidentPriority.Critical, 60, 480, From);

        Assert.Equal(60, rule.ReactionMinutes);
        Assert.Equal(480, rule.ResolutionMinutes);
        Assert.True(rule.IsActive);
    }

    [Fact]
    public void Create_WithResolutionShorterThanReaction_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SlaRule.Create(Guid.CreateVersion7(), "WATER", "PERM", IncidentPriority.Normal, 480, 60, From));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-30)]
    public void Create_WithNonPositiveReaction_Throws(int minutes)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SlaRule.Create(Guid.CreateVersion7(), "WATER", "PERM", IncidentPriority.Normal, minutes, 480, From));
    }

    [Fact]
    public void Version_Create_RequiresPositiveVersionNumber()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SlaRuleVersion.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), 0, 60, 480, From, "admin"));
    }

    [Fact]
    public void Deactivate_TurnsRuleOff()
    {
        var rule = SlaRule.Create(Guid.CreateVersion7(), "WATER", "PERM", IncidentPriority.Normal, 60, 480, From);

        rule.Deactivate();

        Assert.False(rule.IsActive);
    }
}
