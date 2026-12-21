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

    [Fact]
    public void MarkAwaitingResident_SetsStatusAndResolvedAt()
    {
        var incident = CreateIncident();
        var resolvedAt = Now.AddHours(4);

        incident.MarkAwaitingResident(resolvedAt);

        Assert.Equal(IncidentStatus.AwaitingResident, incident.Status);
        Assert.Equal(resolvedAt, incident.ResolvedAt);
        Assert.Equal(resolvedAt, incident.UpdatedAt);
        Assert.Null(incident.ClosedAt);
    }

    [Fact]
    public void ConfirmByResident_ClosesIncident()
    {
        var incident = CreateIncident();
        incident.MarkAwaitingResident(Now.AddHours(4));
        var confirmedAt = Now.AddDays(2);

        incident.ConfirmByResident(confirmedAt);

        Assert.Equal(IncidentStatus.Closed, incident.Status);
        Assert.Equal(IncidentCloseReason.ResidentConfirmed, incident.CloseReason);
        Assert.Equal(confirmedAt, incident.ClosedAt);
        Assert.Equal(confirmedAt, incident.UpdatedAt);
    }

    [Fact]
    public void RejectByResident_ReturnsIncidentToInProgress()
    {
        var incident = CreateIncident();
        incident.MarkAwaitingResident(Now.AddHours(4));
        var rejectedAt = Now.AddDays(2);

        incident.RejectByResident(rejectedAt);

        Assert.Equal(IncidentStatus.InProgress, incident.Status);
        Assert.Null(incident.CloseReason);
        Assert.Null(incident.ClosedAt);
        Assert.Equal(rejectedAt, incident.UpdatedAt);
    }

    [Fact]
    public void CloseByAdminDecision_StoresDecisionComment()
    {
        var incident = CreateIncident();
        var closedAt = Now.AddHours(4);

        incident.CloseByAdminDecision(closedAt, "  Подтверждено по акту проверки.  ");

        Assert.Equal(IncidentStatus.Closed, incident.Status);
        Assert.Equal(IncidentCloseReason.AdminDecision, incident.CloseReason);
        Assert.Equal("Подтверждено по акту проверки.", incident.CloseComment);
        Assert.Equal(closedAt, incident.ClosedAt);
        Assert.Equal(closedAt, incident.UpdatedAt);
    }

    [Fact]
    public void CloseByAdminDecision_WithoutComment_LeavesCommentNull()
    {
        var incident = CreateIncident();

        incident.CloseByAdminDecision(Now.AddHours(4));

        Assert.Equal(IncidentCloseReason.AdminDecision, incident.CloseReason);
        Assert.Null(incident.CloseComment);
    }

    [Fact]
    public void CloseByTimeout_ClosesWithAutoTimeout()
    {
        var incident = CreateIncident();
        incident.MarkAwaitingResident(Now.AddHours(4));
        var closedAt = Now.AddDays(7).AddHours(4);

        incident.CloseByTimeout(closedAt);

        Assert.Equal(IncidentStatus.Closed, incident.Status);
        Assert.Equal(IncidentCloseReason.AutoTimeout, incident.CloseReason);
        Assert.Equal(closedAt, incident.ClosedAt);
    }

    [Fact]
    public void ConfirmByResident_WhenIncidentIsNotAwaiting_Throws()
    {
        var incident = CreateIncident();

        Assert.Throws<InvalidOperationException>(() => incident.ConfirmByResident(Now));
    }

    [Fact]
    public void MarkAwaitingResident_OnClosedIncident_Throws()
    {
        var incident = CreateIncident();
        incident.MarkAwaitingResident(Now.AddHours(4));
        incident.ConfirmByResident(Now.AddDays(1));

        Assert.Throws<InvalidOperationException>(() => incident.MarkAwaitingResident(Now.AddDays(2)));
    }

    private static Incident CreateIncident()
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

        return Incident.Register(report, Now);
    }
}
