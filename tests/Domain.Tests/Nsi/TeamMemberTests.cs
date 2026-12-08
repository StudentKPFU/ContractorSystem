using NSIService.Domain.Employees;
using Xunit;

namespace Domain.Tests.Nsi;

/// <summary>
/// Инварианты состава бригады: выход фиксируется один раз и не раньше вступления.
/// </summary>
public sealed class TeamMemberTests
{
    private static readonly DateTimeOffset Joined = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_StartsActive()
    {
        var member = TeamMember.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), TeamMemberRole.Worker, Joined);

        Assert.True(member.IsActive);
        Assert.Equal(Joined, member.JoinedAt);
        Assert.Null(member.LeftAt);
    }

    [Fact]
    public void Leave_ClosesMembership()
    {
        var member = TeamMember.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), TeamMemberRole.Worker, Joined);
        var leftAt = Joined.AddMonths(6);

        member.Leave(leftAt);

        Assert.False(member.IsActive);
        Assert.Equal(leftAt, member.LeftAt);
    }

    [Fact]
    public void Leave_Twice_Throws()
    {
        var member = TeamMember.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), TeamMemberRole.Foreman, Joined);
        member.Leave(Joined.AddMonths(1));

        Assert.Throws<InvalidOperationException>(() => member.Leave(Joined.AddMonths(2)));
    }

    [Fact]
    public void Leave_BeforeJoin_Throws()
    {
        var member = TeamMember.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), TeamMemberRole.Worker, Joined);

        Assert.Throws<ArgumentOutOfRangeException>(() => member.Leave(Joined.AddDays(-1)));
    }
}
