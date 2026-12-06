using IncidentService.Domain.Incidents;
using IncidentService.Domain.Reports;
using Xunit;

namespace Domain.Tests.Incidents;

/// <summary>
/// Инварианты инцидента: он рождается только из обращения.
/// </summary>
public sealed class IncidentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Register_CopiesCategoryCoordinatesAndReportLink()
    {
        var report = Report.Create(
            residentId: Guid.CreateVersion7(),
            idempotencyKey: Guid.CreateVersion7(),
            channel: ReportChannel.Portal,
            categoryCode: "HEATING",
            description: "Нет отопления в подъезде.",
            addressText: null,
            latitude: 55.75,
            longitude: 37.61,
            attachmentIds: [],
            now: Now);

        var incident = Incident.Register(report, Now);

        Assert.Equal(report.Id, incident.ReportId);
        Assert.Equal(report.CategoryCode, incident.CategoryCode);
        Assert.Equal(report.Latitude, incident.Latitude);
        Assert.Equal(report.Longitude, incident.Longitude);
        Assert.Equal(IncidentStatus.Registered, incident.Status);
        Assert.Equal(Now, incident.RegisteredAt);
        Assert.Null(incident.AssetId);
        Assert.NotEqual(Guid.Empty, incident.Id);
        Assert.NotEqual(report.Id, incident.Id);
    }

    [Fact]
    public void Register_WithoutReport_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => Incident.Register(null!, Now));
    }
}
