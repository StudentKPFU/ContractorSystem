using IncidentService.Domain.Incidents;
using Xunit;

namespace Domain.Tests.Incidents;

/// <summary>Инварианты окна подтверждения жителем.</summary>
public sealed class IncidentComplaintWindowTests
{
    private static readonly DateTimeOffset OpenedAt = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Open_SetsSevenDayWindow()
    {
        var window = CreateWindow();

        Assert.Equal(ComplaintWindowStatus.Open, window.Status);
        Assert.Equal(OpenedAt, window.OpenedAt);
        Assert.Equal(OpenedAt.AddDays(7), window.ExpiresAt);
        Assert.Null(window.ClosedAt);
    }

    [Fact]
    public void Confirm_BeforeExpiry_ClosesWindow()
    {
        var window = CreateWindow();
        var at = OpenedAt.AddDays(2);

        window.Confirm(at);

        Assert.Equal(ComplaintWindowStatus.Confirmed, window.Status);
        Assert.Equal(at, window.ClosedAt);
    }

    [Fact]
    public void Reject_BeforeExpiry_ClosesWindow()
    {
        var window = CreateWindow();
        var at = OpenedAt.AddDays(2);

        window.Reject(at);

        Assert.Equal(ComplaintWindowStatus.Rejected, window.Status);
        Assert.Equal(at, window.ClosedAt);
    }

    [Fact]
    public void Confirm_AtExpiry_Throws()
    {
        var window = CreateWindow();

        Assert.Throws<InvalidOperationException>(() => window.Confirm(window.ExpiresAt));
    }

    [Fact]
    public void Expire_BeforeExpiry_ReturnsFalse()
    {
        var window = CreateWindow();

        Assert.False(window.Expire(window.ExpiresAt.AddTicks(-1)));
        Assert.Equal(ComplaintWindowStatus.Open, window.Status);
    }

    [Fact]
    public void Expire_AtExpiry_ClosesWindow()
    {
        var window = CreateWindow();

        Assert.True(window.Expire(window.ExpiresAt));
        Assert.Equal(ComplaintWindowStatus.Expired, window.Status);
        Assert.Equal(window.ExpiresAt, window.ClosedAt);
    }

    [Fact]
    public void Expire_AfterDecision_ReturnsFalse()
    {
        var window = CreateWindow();
        window.Confirm(OpenedAt.AddDays(1));

        Assert.False(window.Expire(OpenedAt.AddDays(8)));
        Assert.Equal(ComplaintWindowStatus.Confirmed, window.Status);
    }

    private static IncidentComplaintWindow CreateWindow()
        => IncidentComplaintWindow.Open(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            OpenedAt);
}
