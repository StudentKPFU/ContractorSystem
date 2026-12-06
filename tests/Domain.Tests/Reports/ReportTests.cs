using IncidentService.Domain.Reports;
using Xunit;

namespace Domain.Tests.Reports;

/// <summary>
/// Инварианты обращения: их нельзя нарушить, минуя <see cref="Report.Create"/>.
/// </summary>
public sealed class ReportTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_SetsValidatedStatusAndTimestamps()
    {
        var report = CreateReport();

        Assert.Equal(ReportStatus.Validated, report.Status);
        Assert.Equal(Now, report.CreatedAt);
        Assert.Equal(Now, report.ValidatedAt);
        Assert.NotEqual(Guid.Empty, report.Id);
    }

    [Fact]
    public void Create_WithAttachments_AddsThemToReport()
    {
        var attachmentIds = new[] { Guid.CreateVersion7(), Guid.CreateVersion7() };

        var report = CreateReport(attachmentIds);

        Assert.Equal(2, report.Attachments.Count);
        Assert.All(report.Attachments, attachment => Assert.Equal(report.Id, attachment.ReportId));
        Assert.Equal(attachmentIds, report.Attachments.Select(attachment => attachment.AttachmentId));
    }

    [Fact]
    public void Create_WithoutAttachments_IsAllowed()
    {
        var report = CreateReport([]);

        Assert.Empty(report.Attachments);
    }

    [Theory]
    [InlineData(90.1)]
    [InlineData(-90.1)]
    public void Create_WithOutOfRangeLatitude_Throws(double latitude)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateReport(latitude: latitude));
    }

    [Theory]
    [InlineData(180.1)]
    [InlineData(-180.1)]
    public void Create_WithOutOfRangeLongitude_Throws(double longitude)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateReport(longitude: longitude));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithoutCategory_Throws(string categoryCode)
    {
        Assert.Throws<ArgumentException>(() => CreateReport(categoryCode: categoryCode));
    }

    [Fact]
    public void Create_WithoutDescription_Throws()
    {
        Assert.Throws<ArgumentException>(() => CreateReport(description: " "));
    }

    [Fact]
    public void Create_WithEmptyAttachmentId_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateReport([Guid.Empty]));
    }

    private static Report CreateReport(
        IReadOnlyList<Guid>? attachmentIds = null,
        string categoryCode = "WATER",
        string description = "Прорыв трубы во дворе.",
        double latitude = 55.75,
        double longitude = 37.61)
        => Report.Create(
            residentId: Guid.CreateVersion7(),
            idempotencyKey: Guid.CreateVersion7(),
            channel: ReportChannel.Portal,
            categoryCode: categoryCode,
            description: description,
            addressText: "ул. Ленина, 10",
            latitude: latitude,
            longitude: longitude,
            attachmentIds: attachmentIds ?? [],
            now: Now);
}
