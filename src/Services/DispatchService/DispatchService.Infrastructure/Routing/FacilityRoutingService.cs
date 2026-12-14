using DispatchService.Application.Routing;
using DispatchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DispatchService.Infrastructure.Routing;

/// <summary>
/// Маршрутизатор по объектам: ближайший объект в радиусе, ответственность по категории,
/// тип организации с правом получать наряд.
/// </summary>
/// <remarks>
/// Радиус ограничен, чтобы не назначить наряд по объекту с другого конца города. Среди
/// кандидатов выигрывает совпадение вида объекта (если житель его выбрал), затем близость,
/// затем меньший приоритет записи ответственности. Нет кандидатов — ручной разбор.
/// </remarks>
/// <param name="dbContext">Контекст базы Dispatch.</param>
/// <param name="logger">Журнал.</param>
public sealed class FacilityRoutingService(
    DispatchDbContext dbContext,
    ILogger<FacilityRoutingService> logger) : IIncidentRoutingService
{
    /// <summary>Радиус поиска объекта, метры.</summary>
    private const double SearchRadiusMeters = 150d;

    /// <summary>Средний радиус Земли, метры.</summary>
    private const double EarthRadiusMeters = 6_371_000d;

    /// <inheritdoc />
    public async Task<RoutingDecision> RouteAsync(
        string categoryCode,
        string? assetKindCode,
        double latitude,
        double longitude,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;

        var projectionVersion = await dbContext.ProjectionStates
            .AsNoTracking()
            .Where(state => state.Scope == "Facilities")
            .Select(state => state.Version)
            .SingleOrDefaultAsync(cancellationToken);

        if (projectionVersion < 1)
        {
            logger.LogWarning("Проекция объектов не синхронизирована: маршрутизация невозможна.");
            return new RoutingDecision(false, null, null, 1, "Проекция справочников не загружена");
        }

        var candidates = await (
                from responsibility in dbContext.FacilityResponsibilityProjections
                join facility in dbContext.FacilityProjections on responsibility.FacilityId equals facility.Id
                join organization in dbContext.OrganizationProjections on responsibility.OrganizationId equals organization.Id
                join type in dbContext.OrganizationTypeProjections on organization.OrganizationTypeCode equals type.Code
                where responsibility.CategoryCode == categoryCode
                      && responsibility.ValidFrom <= now
                      && (responsibility.ValidTo == null || responsibility.ValidTo > now)
                      && facility.IsActive
                      && facility.Latitude != null
                      && facility.Longitude != null
                      && organization.Status == "Active"
                      && type.IsActive
                      && type.CanReceiveFromDispatch
                select new
                {
                    responsibility.Priority,
                    FacilityId = facility.Id,
                    facility.AssetKindCode,
                    facility.CityCode,
                    Latitude = facility.Latitude!.Value,
                    Longitude = facility.Longitude!.Value,
                    ContractorId = organization.Id,
                })
            .ToListAsync(cancellationToken);

        var scored = candidates
            .Select(candidate => new
            {
                Candidate = candidate,
                Distance = Haversine(latitude, longitude, candidate.Latitude, candidate.Longitude),
                KindMatches = assetKindCode is null || candidate.AssetKindCode == assetKindCode,
            })
            .Where(item => item.Distance <= SearchRadiusMeters)
            .OrderByDescending(item => item.KindMatches)
            .ThenBy(item => item.Distance)
            .ThenBy(item => item.Candidate.Priority)
            .ToList();

        if (scored.Count == 0)
        {
            logger.LogInformation(
                "Ответственная организация не найдена: категория {Category}, вид {AssetKind}, радиус {Radius} м.",
                categoryCode, assetKindCode ?? "любой", SearchRadiusMeters);

            return new RoutingDecision(false, null, null, projectionVersion,
                $"Нет ответственного объекта в радиусе {SearchRadiusMeters} м");
        }

        var best = scored[0];

        logger.LogInformation(
            "Инцидент маршрутизирован: организация {ContractorId}, объект {FacilityId}, расстояние {Distance:F0} м.",
            best.Candidate.ContractorId, best.Candidate.FacilityId, best.Distance);

        return new RoutingDecision(
            true,
            best.Candidate.ContractorId,
            best.Candidate.FacilityId,
            projectionVersion,
            $"Объект {best.Candidate.FacilityId} в {best.Distance:F0} м",
            best.Candidate.CityCode);
    }

    private static double Haversine(double latitude1, double longitude1, double latitude2, double longitude2)
    {
        var latitudeDelta = ToRadians(latitude2 - latitude1);
        var longitudeDelta = ToRadians(longitude2 - longitude1);

        var a = Math.Sin(latitudeDelta / 2) * Math.Sin(latitudeDelta / 2)
                + Math.Cos(ToRadians(latitude1)) * Math.Cos(ToRadians(latitude2))
                * Math.Sin(longitudeDelta / 2) * Math.Sin(longitudeDelta / 2);

        return EarthRadiusMeters * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180d;
}
