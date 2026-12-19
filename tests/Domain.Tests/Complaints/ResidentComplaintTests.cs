using DispatchService.Domain.Complaints;
using Xunit;

namespace Domain.Tests.Complaints;

/// <summary>Проверяет инварианты претензии жителя.</summary>
public sealed class ResidentComplaintTests
{
    private static readonly DateTimeOffset DecidedAt = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_StoresTrimmedCommentAndEventMetadata()
    {
        var sourceWorkOrderId = Guid.CreateVersion7();
        var incidentId = Guid.CreateVersion7();
        var residentId = Guid.CreateVersion7();
        var sourceEventId = Guid.CreateVersion7();

        var complaint = ResidentComplaint.Create(
            sourceWorkOrderId,
            incidentId,
            residentId,
            "  Работа не выполнена  ",
            DecidedAt,
            DecidedAt.AddSeconds(1),
            sourceEventId);

        Assert.NotEqual(Guid.Empty, complaint.Id);
        Assert.Equal(sourceWorkOrderId, complaint.SourceWorkOrderId);
        Assert.Equal(incidentId, complaint.IncidentId);
        Assert.Equal(residentId, complaint.ResidentId);
        Assert.Equal("Работа не выполнена", complaint.Comment);
        Assert.Equal(DecidedAt, complaint.DecidedAt);
        Assert.Equal(DecidedAt.AddSeconds(1), complaint.ReceivedAt);
        Assert.Equal(sourceEventId, complaint.SourceEventId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithoutMeaningfulComment_StoresNull(string comment)
    {
        var complaint = ResidentComplaint.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            comment,
            DecidedAt,
            DecidedAt,
            Guid.CreateVersion7());

        Assert.Null(complaint.Comment);
    }

    [Fact]
    public void Create_WithTooLongComment_Throws()
    {
        Assert.Throws<ArgumentException>(() => ResidentComplaint.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            new string('а', 2001),
            DecidedAt,
            DecidedAt,
            Guid.CreateVersion7()));
    }

    [Fact]
    public void Create_WithEmptySourceEvent_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ResidentComplaint.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            null,
            DecidedAt,
            DecidedAt,
            Guid.Empty));
    }
}
