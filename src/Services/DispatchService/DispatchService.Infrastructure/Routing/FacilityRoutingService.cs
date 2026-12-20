using System.Data;
using System.Data.Common;
using DispatchService.Application.Routing;
using DispatchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace DispatchService.Infrastructure.Routing;

/// <summary>
/// Маршрутизатор по объектам через PostGIS: попадание точки в геометрию или ближайший объект
/// в радиусе 50 метров, ответственность по категории и тип организации с правом получать наряд.
/// </summary>
/// <remarks>
/// Если житель указал вид объекта, рассматриваются только объекты этого вида; иначе — объекты
/// любых видов. Среди кандидатов выигрывают попадание в геометрию, затем меньшее расстояние,
/// затем меньший приоритет ответственности. Если объект не найден — ищем зону обслуживания
/// по категории (ADR-004); нет и зоны — ручной разбор.
/// </remarks>
/// <param name="dbContext">Контекст базы Dispatch.</param>
/// <param name="logger">Журнал.</param>
public sealed class FacilityRoutingService(
    DispatchDbContext dbContext,
    ILogger<FacilityRoutingService> logger) : IIncidentRoutingService
{
    /// <summary>Радиус поиска объекта, метры.</summary>
    private const double SearchRadiusMeters = 50d;

    private const string RoutingSql = """
        SELECT r.priority,
               f.id AS facility_id,
               f.asset_kind_code,
               f.city_code,
               o.id AS contractor_id,
               CASE WHEN ST_Intersects(f.shape, p.geom) THEN true ELSE false END AS inside,
               ST_Distance(f.shape::geography, p.geom::geography) AS distance_m
        FROM facility_responsibility_projection r
        JOIN facility_projection f ON f.id = r.facility_id
        JOIN organization_projection o ON o.id = r.organization_id
        JOIN organization_type_projection t ON t.code = o.organization_type_code
        CROSS JOIN (SELECT ST_SetSRID(ST_MakePoint(@lon, @lat), 4326) AS geom) p
        WHERE r.category_code = @category
          AND r.valid_from <= @now
          AND (r.valid_to IS NULL OR r.valid_to > @now)
          AND f.is_active
          AND f.shape IS NOT NULL
          AND o.status = 'Active'
          AND t.is_active
          AND t.can_receive_from_dispatch
          AND (ST_Intersects(f.shape, p.geom)
               OR ST_DWithin(f.shape::geography, p.geom::geography, @radius))
        """;

    private const string CoverageRoutingSql = """
        SELECT c.priority,
               c.id AS coverage_area_id,
               c.city_code,
               c.organization_id,
               c.name,
               CASE WHEN ST_Intersects(c.shape, p.geom) THEN true ELSE false END AS inside,
               ST_Distance(c.shape::geography, p.geom::geography) AS distance_m
        FROM coverage_area_projection c
        JOIN organization_projection o ON o.id = c.organization_id
        JOIN organization_type_projection t ON t.code = o.organization_type_code
        CROSS JOIN (SELECT ST_SetSRID(ST_MakePoint(@lon, @lat), 4326) AS geom) p
        WHERE c.valid_from <= @now
          AND (c.valid_to IS NULL OR c.valid_to > @now)
          AND c.shape IS NOT NULL
          AND o.status = 'Active'
          AND t.is_active
          AND t.can_own_coverage
          AND (
              c.covers_all_categories
              OR EXISTS (
                  SELECT 1
                  FROM coverage_area_category_projection cc
                  WHERE cc.coverage_area_id = c.id
                    AND cc.category_code = @category
              )
          )
          AND (ST_Intersects(c.shape, p.geom)
               OR ST_DWithin(c.shape::geography, p.geom::geography, @radius))
        ORDER BY inside DESC, distance_m ASC, c.priority ASC, c.id ASC
        LIMIT 1
        """;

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

        var candidate = await FindBestCandidateAsync(
            categoryCode,
            assetKindCode,
            latitude,
            longitude,
            now,
            cancellationToken);

        if (candidate is null)
        {
            var coverageArea = await FindBestCoverageAreaAsync(
                categoryCode,
                latitude,
                longitude,
                now,
                cancellationToken);

            if (coverageArea is not null)
            {
                var coverageVersion = await GetProjectionVersionAsync("CoverageAreas", cancellationToken);
                var zoneReason = coverageArea.Inside
                    ? $"Зона {coverageArea.Name} ({coverageArea.CoverageAreaId}) содержит точку обращения"
                    : $"Зона {coverageArea.Name} ({coverageArea.CoverageAreaId}) в {coverageArea.DistanceMeters:F0} м";

                logger.LogInformation(
                    "Инцидент маршрутизирован по зоне: организация {ContractorId}, зона {CoverageAreaId}, расстояние {Distance:F0} м.",
                    coverageArea.OrganizationId,
                    coverageArea.CoverageAreaId,
                    coverageArea.DistanceMeters);

                return new RoutingDecision(
                    true,
                    coverageArea.OrganizationId,
                    null,
                    coverageVersion > 0 ? coverageVersion : projectionVersion,
                    zoneReason,
                    coverageArea.CityCode);
            }

            logger.LogInformation(
                "Ответственная организация не найдена: категория {Category}, вид {AssetKind}, радиус {Radius} м.",
                categoryCode,
                assetKindCode ?? "любой",
                SearchRadiusMeters);

            return new RoutingDecision(
                false,
                null,
                null,
                projectionVersion,
                BuildNotFoundReason(assetKindCode));
        }

        var reason = candidate.Inside
            ? $"Объект {candidate.FacilityId} содержит точку обращения"
            : $"Объект {candidate.FacilityId} в {candidate.DistanceMeters:F0} м";

        logger.LogInformation(
            "Инцидент маршрутизирован: организация {ContractorId}, объект {FacilityId}, расстояние {Distance:F0} м.",
            candidate.ContractorId,
            candidate.FacilityId,
            candidate.DistanceMeters);

        return new RoutingDecision(
            true,
            candidate.ContractorId,
            candidate.FacilityId,
            projectionVersion,
            reason,
            candidate.CityCode);
    }

    private async Task<RoutingCandidate?> FindBestCandidateAsync(
        string categoryCode,
        string? assetKindCode,
        double latitude,
        double longitude,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var sql = RoutingSql;
        if (assetKindCode is not null)
        {
            sql += "\n          AND f.asset_kind_code = @asset_kind";
        }

        sql += "\nORDER BY inside DESC, distance_m ASC, r.priority ASC, f.id ASC\nLIMIT 1";

        var connection = dbContext.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;

        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();

            AddParameter(command, "category", categoryCode);
            AddParameter(command, "lat", latitude);
            AddParameter(command, "lon", longitude);
            AddParameter(command, "radius", SearchRadiusMeters);
            AddParameter(command, "now", now);
            if (assetKindCode is not null)
            {
                AddParameter(command, "asset_kind", assetKindCode);
            }

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            return new RoutingCandidate(
                reader.GetGuid(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetGuid(4),
                reader.GetInt32(0),
                reader.GetBoolean(5),
                reader.GetDouble(6));
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }

    private async Task<long> GetProjectionVersionAsync(string scope, CancellationToken cancellationToken)
        => await dbContext.ProjectionStates
            .AsNoTracking()
            .Where(state => state.Scope == scope)
            .Select(state => state.Version)
            .SingleOrDefaultAsync(cancellationToken);

    private async Task<CoverageAreaCandidate?> FindBestCoverageAreaAsync(
        string categoryCode,
        double latitude,
        double longitude,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var connection = dbContext.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;

        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = CoverageRoutingSql;
            command.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();

            AddParameter(command, "category", categoryCode);
            AddParameter(command, "lat", latitude);
            AddParameter(command, "lon", longitude);
            AddParameter(command, "radius", SearchRadiusMeters);
            AddParameter(command, "now", now);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            return new CoverageAreaCandidate(
                reader.GetGuid(1),
                reader.GetString(2),
                reader.GetGuid(3),
                reader.GetString(4),
                reader.GetInt32(0),
                reader.GetBoolean(5),
                reader.GetDouble(6));
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private static string BuildNotFoundReason(string? assetKindCode)
        => assetKindCode is null
            ? $"Нет ответственного объекта в радиусе {SearchRadiusMeters} м"
            : $"Нет ответственного объекта вида {assetKindCode} в радиусе {SearchRadiusMeters} м";

    private sealed record RoutingCandidate(
        Guid FacilityId,
        string AssetKindCode,
        string CityCode,
        Guid ContractorId,
        int Priority,
        bool Inside,
        double DistanceMeters);

    private sealed record CoverageAreaCandidate(
        Guid CoverageAreaId,
        string CityCode,
        Guid OrganizationId,
        string Name,
        int Priority,
        bool Inside,
        double DistanceMeters);

}
