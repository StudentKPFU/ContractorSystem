using DispatchService.Application.Incidents;
using DispatchService.Application.Routing;
using DispatchService.Domain.WorkOrders;
using DispatchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DispatchService.Infrastructure.Incidents;

/// <summary>
/// Определяет дубликаты по правилам ADR-015: категория, место, окно времени и активный наряд.
/// </summary>
/// <remarks>
/// Снимком места и бизнес-временем служит первичный инцидент самого наряда. Сравнение только
/// с ним не даёт цепочке уже привязанных дубликатов уводить поиск далеко от исходной точки.
/// Окно симметрично относительно переданного момента проверки: для нового инцидента это его
/// регистрация, для претензии — момент запроса новой работы. Расстояние считается по тем же
/// точкам, что хранит наряд; PostGIS для этого не требуется.
/// </remarks>
/// <param name="dbContext">Контекст базы данных Dispatch.</param>
/// <param name="logger">Журнал.</param>
public sealed class WorkOrderDuplicateResolver(
    DispatchDbContext dbContext,
    ILogger<WorkOrderDuplicateResolver> logger) : IWorkOrderDuplicateResolver
{
    /// <inheritdoc />
    public async Task<WorkOrderDuplicateMatch?> ResolveAsync(
        IncidentSnapshot incident,
        DateTimeOffset referenceAt,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(incident);

        var settings = await dbContext.CategoryProjections
            .AsNoTracking()
            .Where(category => category.Code == incident.CategoryCode)
            .Select(category => new
            {
                category.DuplicateWindowHours,
                category.DuplicateRadiusMeters,
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (settings is null)
        {
            logger.LogWarning(
                "Категория {CategoryCode} отсутствует в проекции: дубликат для инцидента {IncidentId} не определяется.",
                incident.CategoryCode,
                incident.IncidentId);
            return null;
        }

        if (settings.DuplicateWindowHours < 0 || settings.DuplicateRadiusMeters < 0)
        {
            logger.LogWarning(
                "Для категории {CategoryCode} заданы некорректные параметры дубликатов: окно {WindowHours}, радиус {RadiusMeters}.",
                incident.CategoryCode,
                settings.DuplicateWindowHours,
                settings.DuplicateRadiusMeters);
            return null;
        }

        var checkAt = referenceAt.ToUniversalTime();
        var windowStart = checkAt.AddHours(-settings.DuplicateWindowHours);
        var windowEnd = checkAt.AddHours(settings.DuplicateWindowHours);

        var candidates = await (
                from workOrder in dbContext.WorkOrders.AsNoTracking()
                join link in dbContext.WorkOrderIncidents.AsNoTracking()
                    on workOrder.Id equals link.WorkOrderId
                where workOrder.CategoryCode == incident.CategoryCode
                      && workOrder.Status != WorkOrderStatus.Closed
                      && link.LinkType == WorkOrderIncidentLinkType.Primary
                      && link.IncidentRegisteredAt >= windowStart
                      && link.IncidentRegisteredAt <= windowEnd
                select new
                {
                    workOrder.Id,
                    workOrder.AssetId,
                    workOrder.Latitude,
                    workOrder.Longitude,
                    workOrder.CreatedAt,
                })
            .ToListAsync(cancellationToken);

        var match = candidates
            .Select(workOrder => new
            {
                WorkOrder = workOrder,
                MatchesAsset = incident.AssetId is { } assetId && workOrder.AssetId == assetId,
                DistanceMeters = GeoDistance.CalculateMeters(
                    incident.Latitude,
                    incident.Longitude,
                    workOrder.Latitude,
                    workOrder.Longitude),
            })
            .Where(candidate =>
                candidate.MatchesAsset
                || candidate.DistanceMeters <= settings.DuplicateRadiusMeters)
            .OrderBy(candidate => candidate.WorkOrder.CreatedAt)
            .ThenBy(candidate => candidate.WorkOrder.Id)
            .FirstOrDefault();

        if (match is null)
        {
            return null;
        }

        var reason = match.MatchesAsset
            ? "Совпадение по assetId"
            : $"Совпадение по расстоянию: {match.DistanceMeters:F0} м";

        return new WorkOrderDuplicateMatch(match.WorkOrder.Id, reason);
    }
}
