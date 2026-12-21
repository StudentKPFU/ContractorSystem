using System.Globalization;
using DispatchService.Infrastructure.Persistence;
using DispatchService.Infrastructure.Routing;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Integration.Tests.Routing;

/// <summary>
/// Маршрутизация по объектам через PostGIS: геометрия, радиус 50 м, ответственность по категории
/// и подсказка вида объекта.
/// </summary>
/// <remarks>
/// Проверяется на настоящем PostgreSQL с PostGIS: попадание в полигон/мультиполигон, близость
/// линии/точки, перекрытие объектов и строгий фильтр по виду объекта.
/// </remarks>
[Collection(NsiCollection.Name)]
public sealed class FacilityRoutingServiceTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const double BaseLatitude = 55.7500;
    private const double BaseLongitude = 37.6100;
    private const double HalfSize = 0.0003;

    private static readonly Guid OrganizationA = Guid.Parse("018f0000-0000-7000-8000-0000000000a1");
    private static readonly Guid OrganizationB = Guid.Parse("018f0000-0000-7000-8000-0000000000b1");
    private static readonly Guid FacilityA = Guid.Parse("018f0000-0000-7000-8000-0000000000a2");
    private static readonly Guid FacilityB = Guid.Parse("018f0000-0000-7000-8000-0000000000b2");

    private DispatchDbContext _dbContext = default!;
    private FacilityRoutingService _router = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_routing_{Guid.NewGuid():N}",
            CancellationToken.None);

        var options = new DbContextOptionsBuilder<DispatchDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options;

        _dbContext = new DispatchDbContext(options);
        await _dbContext.Database.MigrateAsync();

        _router = new FacilityRoutingService(_dbContext, NullLogger<FacilityRoutingService>.Instance);

        await SeedBaseAsync();
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _dbContext.DisposeAsync();

    [Fact]
    public async Task Route_ReturnsPolygonContainingPoint()
    {
        await AddFacilityAsync(FacilityA, OrganizationA, "ApartmentBuilding", PolygonWkt(BaseLatitude, BaseLongitude));

        var decision = await _router.RouteAsync("WATER", "ApartmentBuilding", BaseLatitude, BaseLongitude, CancellationToken.None);

        Assert.True(decision.IsRouted);
        Assert.Equal(OrganizationA, decision.ContractorId);
        Assert.Equal(FacilityA, decision.FacilityId);
        Assert.Equal("PERM", decision.CityCode);
        Assert.Contains("содержит", decision.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Route_ReturnsPointObjectWithinRadius()
    {
        var latitude = BaseLatitude;
        var longitude = BaseLongitude + 0.0004;
        await AddFacilityAsync(FacilityA, OrganizationA, "Lift", PointWkt(latitude, longitude));

        var decision = await _router.RouteAsync("WATER", "Lift", BaseLatitude, BaseLongitude, CancellationToken.None);

        Assert.True(decision.IsRouted);
        Assert.Equal(OrganizationA, decision.ContractorId);
        Assert.Equal(FacilityA, decision.FacilityId);
    }

    [Fact]
    public async Task Route_ReturnsLineObjectWithinRadius()
    {
        await AddFacilityAsync(FacilityA, OrganizationA, "WaterPipe", LineWkt(BaseLatitude, BaseLongitude));

        var decision = await _router.RouteAsync("WATER", "WaterPipe", BaseLatitude + 0.0002, BaseLongitude, CancellationToken.None);

        Assert.True(decision.IsRouted);
        Assert.Equal(OrganizationA, decision.ContractorId);
        Assert.Equal(FacilityA, decision.FacilityId);
    }

    [Fact]
    public async Task Route_ReturnsMultiLineStringWithinRadius()
    {
        await AddFacilityAsync(FacilityA, OrganizationA, "WaterPipe", MultiLineWkt(BaseLatitude, BaseLongitude));

        var decision = await _router.RouteAsync("WATER", "WaterPipe", BaseLatitude + 0.0002, BaseLongitude, CancellationToken.None);

        Assert.True(decision.IsRouted);
        Assert.Equal(OrganizationA, decision.ContractorId);
        Assert.Equal(FacilityA, decision.FacilityId);
    }

    [Fact]
    public async Task Route_ReturnsMultiPolygonContainingPoint()
    {
        await AddFacilityAsync(FacilityA, OrganizationA, "ApartmentBuilding", MultiPolygonWkt(BaseLatitude, BaseLongitude));

        var decision = await _router.RouteAsync("WATER", "ApartmentBuilding", BaseLatitude, BaseLongitude, CancellationToken.None);

        Assert.True(decision.IsRouted);
        Assert.Equal(OrganizationA, decision.ContractorId);
        Assert.Equal(FacilityA, decision.FacilityId);
        Assert.Contains("содержит", decision.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Route_TreatsPointOnPolygonBoundaryAsInside()
    {
        await AddFacilityAsync(FacilityA, OrganizationA, "ApartmentBuilding", PolygonWkt(BaseLatitude, BaseLongitude));

        var decision = await _router.RouteAsync(
            "WATER",
            "ApartmentBuilding",
            BaseLatitude - HalfSize,
            BaseLongitude,
            CancellationToken.None);

        Assert.True(decision.IsRouted);
        Assert.Equal(FacilityA, decision.FacilityId);
        Assert.Contains("содержит", decision.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Route_RespectsFiftyMeterRadius()
    {
        await AddFacilityAsync(FacilityA, OrganizationA, "Lift", PointWkt(BaseLatitude, BaseLongitude + 0.001));

        var outside = await _router.RouteAsync("WATER", "Lift", BaseLatitude, BaseLongitude, CancellationToken.None);

        Assert.False(outside.IsRouted);
        Assert.Contains("50", outside.Reason, StringComparison.Ordinal);

        await AddFacilityAsync(FacilityB, OrganizationB, "Lift", PointWkt(BaseLatitude, BaseLongitude + 0.0004));
        var inside = await _router.RouteAsync("WATER", "Lift", BaseLatitude, BaseLongitude, CancellationToken.None);

        Assert.True(inside.IsRouted);
        Assert.Equal(OrganizationB, inside.ContractorId);
        Assert.Equal(FacilityB, inside.FacilityId);
    }

    [Fact]
    public async Task Route_WithoutAssetKind_PicksClosestObject()
    {
        await AddFacilityAsync(FacilityA, OrganizationA, "ApartmentBuilding", PointWkt(BaseLatitude, BaseLongitude + 0.0004));
        await AddFacilityAsync(FacilityB, OrganizationB, "ApartmentBuilding", PointWkt(BaseLatitude, BaseLongitude + 0.0002));

        var decision = await _router.RouteAsync("WATER", null, BaseLatitude, BaseLongitude, CancellationToken.None);

        Assert.True(decision.IsRouted);
        Assert.Equal(OrganizationB, decision.ContractorId);
        Assert.Equal(FacilityB, decision.FacilityId);
    }

    [Fact]
    public async Task Route_PrefersLowerPriorityWhenDistanceEqual()
    {
        await AddFacilityAsync(FacilityA, OrganizationA, "ApartmentBuilding", PolygonWkt(BaseLatitude, BaseLongitude), priority: 1);
        await AddFacilityAsync(FacilityB, OrganizationB, "ApartmentBuilding", PolygonWkt(BaseLatitude, BaseLongitude), priority: 0);

        var decision = await _router.RouteAsync("WATER", "ApartmentBuilding", BaseLatitude, BaseLongitude, CancellationToken.None);

        Assert.True(decision.IsRouted);
        Assert.Equal(OrganizationB, decision.ContractorId);
        Assert.Equal(FacilityB, decision.FacilityId);
    }

    [Fact]
    public async Task Route_PrefersMatchingKindWhenGeometriesOverlap()
    {
        await AddFacilityAsync(FacilityA, OrganizationA, "ApartmentBuilding", PolygonWkt(BaseLatitude, BaseLongitude));
        await AddFacilityAsync(FacilityB, OrganizationB, "WaterPipe", LineWkt(BaseLatitude, BaseLongitude));

        var pipe = await _router.RouteAsync("WATER", "WaterPipe", BaseLatitude, BaseLongitude, CancellationToken.None);
        var building = await _router.RouteAsync("WATER", "ApartmentBuilding", BaseLatitude, BaseLongitude, CancellationToken.None);

        Assert.Equal(FacilityB, pipe.FacilityId);
        Assert.Equal(OrganizationB, pipe.ContractorId);
        Assert.Equal(FacilityA, building.FacilityId);
        Assert.Equal(OrganizationA, building.ContractorId);
    }

    [Fact]
    public async Task Route_WithAssetKind_DoesNotFallbackToOtherKind()
    {
        await AddFacilityAsync(FacilityA, OrganizationA, "ApartmentBuilding", PolygonWkt(BaseLatitude, BaseLongitude));

        var mismatch = await _router.RouteAsync("WATER", "WaterPipe", BaseLatitude, BaseLongitude, CancellationToken.None);
        var withoutKind = await _router.RouteAsync("WATER", null, BaseLatitude, BaseLongitude, CancellationToken.None);

        Assert.False(mismatch.IsRouted);
        Assert.Contains("WaterPipe", mismatch.Reason, StringComparison.Ordinal);
        Assert.True(withoutKind.IsRouted);
        Assert.Equal(FacilityA, withoutKind.FacilityId);
    }

    [Fact]
    public async Task Route_PrefersContainingPolygonOverNearbyLineWithoutKind()
    {
        await AddFacilityAsync(FacilityA, OrganizationA, "ApartmentBuilding", PolygonWkt(BaseLatitude, BaseLongitude));
        await AddFacilityAsync(FacilityB, OrganizationB, "WaterPipe", LineWkt(BaseLatitude + 0.0002, BaseLongitude));

        var decision = await _router.RouteAsync("WATER", null, BaseLatitude, BaseLongitude, CancellationToken.None);

        Assert.True(decision.IsRouted);
        Assert.Equal(OrganizationA, decision.ContractorId);
        Assert.Equal(FacilityA, decision.FacilityId);
    }


    private static string PointWkt(double latitude, double longitude)
        => $"POINT({F(longitude)} {F(latitude)})";

    private static string PolygonWkt(double latitude, double longitude)
        => $"POLYGON(({F(longitude - HalfSize)} {F(latitude - HalfSize)}, "
           + $"{F(longitude + HalfSize)} {F(latitude - HalfSize)}, "
           + $"{F(longitude + HalfSize)} {F(latitude + HalfSize)}, "
           + $"{F(longitude - HalfSize)} {F(latitude + HalfSize)}, "
           + $"{F(longitude - HalfSize)} {F(latitude - HalfSize)}))";

    private static string MultiPolygonWkt(double latitude, double longitude)
        => $"MULTIPOLYGON((({F(longitude - HalfSize)} {F(latitude - HalfSize)}, "
           + $"{F(longitude + HalfSize)} {F(latitude - HalfSize)}, "
           + $"{F(longitude + HalfSize)} {F(latitude + HalfSize)}, "
           + $"{F(longitude - HalfSize)} {F(latitude + HalfSize)}, "
           + $"{F(longitude - HalfSize)} {F(latitude - HalfSize)})), "
           + $"(({F(longitude + 0.001)} {F(latitude + 0.001)}, "
           + $"{F(longitude + 0.0015)} {F(latitude + 0.001)}, "
           + $"{F(longitude + 0.0015)} {F(latitude + 0.0015)}, "
           + $"{F(longitude + 0.001)} {F(latitude + 0.0015)}, "
           + $"{F(longitude + 0.001)} {F(latitude + 0.001)})))";

    private static string LineWkt(double latitude, double longitude)
        => $"LINESTRING({F(longitude - 0.0004)} {F(latitude)}, {F(longitude + 0.0004)} {F(latitude)})";

    private static string MultiLineWkt(double latitude, double longitude)
        => $"MULTILINESTRING(({F(longitude - 0.0004)} {F(latitude)}, {F(longitude + 0.0004)} {F(latitude)}), "
           + $"({F(longitude - 0.0004)} {F(latitude + 0.00004)}, {F(longitude + 0.0004)} {F(latitude + 0.00004)}))";

    private static string F(double value) => value.ToString("0.#######", CultureInfo.InvariantCulture);

    private async Task SeedBaseAsync()
    {
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into organization_type_projection (code, name, can_own_coverage, can_receive_from_dispatch, is_active) values ('ManagementCompany', 'УК', true, true, true)");
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into organization_projection (id, code, city_code, organization_type_code, legal_name, status, is_independent_crew) values ({OrganizationA}, 'ald', 'PERM', 'ManagementCompany', 'АЛД', 'Active', false), ({OrganizationB}, 'water', 'PERM', 'ManagementCompany', 'Водоканал', 'Active', false)");
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into projection_state (scope, version, checksum, synced_at, row_count) values ('Facilities', 1, 'test', now(), 2)");
    }

    private async Task AddFacilityAsync(
        Guid facilityId,
        Guid organizationId,
        string assetKindCode,
        string shapeWkt,
        string categoryCode = "WATER",
        int priority = 0)
    {
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into facility_projection (id, city_code, asset_kind_code, name, shape, is_active) values ({facilityId}, 'PERM', {assetKindCode}, 'Объект', ST_GeomFromText({shapeWkt}, 4326), true)");
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into facility_responsibility_projection (facility_id, category_code, valid_from, organization_id, priority, valid_to) values ({facilityId}, {categoryCode}, now() - interval '1 hour', {organizationId}, {priority}, null)");
    }
}
