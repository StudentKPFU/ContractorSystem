using IncidentService.Domain.Incidents;
using IncidentService.Domain.Reports;
using IncidentService.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Integration.Tests.Reports;

/// <summary>Небольшие данные для тестов окна подтверждения.</summary>
internal static class IncidentClosureSeed
{
    /// <summary>Создаёт обращение и инцидент, принятый диспетчером и ожидающий жителя.</summary>
    public static async Task<IncidentSeed> AwaitingAsync(
        IncidentApiFactory factory,
        Guid residentId,
        DateTimeOffset windowOpenedAt,
        bool withWindow = true)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();

        var report = CreateReport(residentId, windowOpenedAt.AddHours(-3));
        var incident = Incident.Register(report, report.CreatedAt);
        var windowSourceWorkOrderId = Guid.CreateVersion7();

        incident.MarkAwaitingResident(windowOpenedAt);

        dbContext.Reports.Add(report);
        dbContext.Incidents.Add(incident);
        if (withWindow)
        {
            dbContext.ComplaintWindows.Add(
                IncidentComplaintWindow.Open(incident.Id, windowSourceWorkOrderId, windowOpenedAt));
        }

        await dbContext.SaveChangesAsync();
        return new IncidentSeed(report.Id, incident.Id, residentId, windowSourceWorkOrderId);
    }

    /// <summary>Создаёт только зарегистрированные обращение и инцидент.</summary>
    public static async Task<IncidentSeed> RegisteredAsync(
        IncidentApiFactory factory,
        Guid residentId,
        DateTimeOffset createdAt)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IncidentDbContext>();
        var report = CreateReport(residentId, createdAt);
        var incident = Incident.Register(report, createdAt);
        dbContext.Reports.Add(report);
        dbContext.Incidents.Add(incident);
        await dbContext.SaveChangesAsync();
        return new IncidentSeed(report.Id, incident.Id, residentId, null);
    }

    private static Report CreateReport(Guid residentId, DateTimeOffset createdAt)
        => Report.Create(
            residentId: residentId,
            idempotencyKey: Guid.CreateVersion7(),
            channel: ReportChannel.Portal,
            categoryCode: "WATER",
            description: "Прорыв трубы во дворе.",
            addressText: "ул. Ленина, 10",
            latitude: 55.75,
            longitude: 37.61,
            attachmentIds: [Guid.CreateVersion7()],
            now: createdAt);
}

/// <summary>Идентификаторы созданного инцидента.</summary>
/// <param name="ReportId">Обращение.</param>
/// <param name="IncidentId">Инцидент.</param>
/// <param name="ResidentId">Житель.</param>
/// <param name="SourceWorkOrderId">Исходный наряд окна.</param>
internal sealed record IncidentSeed(
    Guid ReportId,
    Guid IncidentId,
    Guid ResidentId,
    Guid? SourceWorkOrderId);
