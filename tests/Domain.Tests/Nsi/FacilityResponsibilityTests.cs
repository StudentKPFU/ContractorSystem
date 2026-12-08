using NSIService.Domain.Assets;
using Xunit;

namespace Domain.Tests.Nsi;

/// <summary>
/// Инварианты ответственности за объект: действующая запись закрывается один раз и позже начала.
/// </summary>
public sealed class FacilityResponsibilityTests
{
    private static readonly DateTimeOffset Since = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_StartsAsActiveResponsibility()
    {
        var responsibility = CreateResponsibility();

        Assert.Null(responsibility.ValidTo);
        Assert.Equal(ResponsibilitySource.Nsi, responsibility.AssignedBy);
        Assert.Equal(0, responsibility.Priority);
    }

    [Fact]
    public void Close_SetsValidToAndKeepsHistory()
    {
        var responsibility = CreateResponsibility();
        var closedAt = Since.AddDays(10);

        responsibility.Close(closedAt);

        Assert.Equal(closedAt, responsibility.ValidTo);
    }

    [Fact]
    public void Close_Twice_Throws()
    {
        var responsibility = CreateResponsibility();
        responsibility.Close(Since.AddDays(10));

        Assert.Throws<InvalidOperationException>(() => responsibility.Close(Since.AddDays(20)));
    }

    [Fact]
    public void Close_BeforeStart_Throws()
    {
        var responsibility = CreateResponsibility();

        Assert.Throws<ArgumentOutOfRangeException>(() => responsibility.Close(Since.AddMinutes(-1)));
    }

    [Fact]
    public void Create_WithNegativePriority_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateResponsibility(priority: -1));
    }

    private static FacilityResponsibility CreateResponsibility(int priority = 0)
        => FacilityResponsibility.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "WATER",
            Guid.CreateVersion7(),
            Since,
            Since,
            priority);
}
