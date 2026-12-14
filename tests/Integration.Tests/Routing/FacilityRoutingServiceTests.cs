using DispatchService.Infrastructure.Persistence;
using DispatchService.Infrastructure.Routing;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NetTopologySuite.Geometries;
using Xunit;

namespace Integration.Tests.Routing;

/// <summary>
/// Маршрутизация по объектам: радиус, ответственность по категории и подсказка вида объекта.
/// </summary>
/// <remarks>
/// Проверяется на настоящем PostgreSQL: маршрутизатор читает проекции, а ручной разбор
/// и выбор между объектами зависят от данных, а не от логики в памяти.
/// </remarks>
[Collection(NsiCollection.Name)]
public sealed class FacilityRoutingServiceTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const double BaseLatitude = 55.7500;
    private const double BaseLongitude = 37.6100;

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

        await SeedProjectionsAsync(_dbContext);
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _dbContext.DisposeAsync();

    [Fact]
    public async Task Route_ReturnsContractorForObjectWithinRadius()
    {
        var decision = await _router.RouteAsync("WATER", "ApartmentBuilding", BaseLatitude, BaseLongitude, CancellationToken.None);

        Assert.True(decision.IsRouted);
        Assert.Equal(OrganizationA, decision.ContractorId);
        Assert.Equal(FacilityA, decision.FacilityId);
        Assert.Equal(1, decision.ProjectionVersion);
        Assert.Equal("PERM", decision.CityCode);
    }

    [Fact]
    public async Task Route_SendsToManualReviewWhenNoObjectWithinRadius()
    {
        var decision = await _router.RouteAsync("WATER", "ApartmentBuilding", BaseLatitude + 0.01, BaseLongitude, CancellationToken.None);

        Assert.False(decision.IsRouted);
        Assert.Null(decision.ContractorId);
        Assert.Contains("150", decision.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Route_PrefersObjectWithMatchingAssetKind()
    {
        var decision = await _router.RouteAsync("WATER", "ApartmentBuilding", BaseLatitude, BaseLongitude + 0.0005, CancellationToken.None);

        Assert.True(decision.IsRouted);
        Assert.Equal(OrganizationA, decision.ContractorId);
        Assert.Equal(FacilityA, decision.FacilityId);
    }

    [Fact]
    public async Task Route_WithoutAssetKind_PicksNearestObject()
    {
        var decision = await _router.RouteAsync("WATER", null, BaseLatitude, BaseLongitude + 0.0005, CancellationToken.None);

        Assert.True(decision.IsRouted);
        Assert.Equal(OrganizationB, decision.ContractorId);
        Assert.Equal(FacilityB, decision.FacilityId);
    }

    private static readonly Guid OrganizationA = Guid.Parse("018f0000-0000-7000-8000-0000000000a1");
    private static readonly Guid OrganizationB = Guid.Parse("018f0000-0000-7000-8000-0000000000b1");
    private static readonly Guid FacilityA = Guid.Parse("018f0000-0000-7000-8000-0000000000a2");
    private static readonly Guid FacilityB = Guid.Parse("018f0000-0000-7000-8000-0000000000b2");

    private static async Task SeedProjectionsAsync(DispatchDbContext dbContext)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into organization_type_projection (code, name, can_own_coverage, can_receive_from_dispatch, is_active) values ('ManagementCompany', 'УК', true, true, true)");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into organization_projection (id, code, city_code, organization_type_code, legal_name, status, is_independent_crew) values ({OrganizationA}, 'ald', 'PERM', 'ManagementCompany', 'АЛД', 'Active', false), ({OrganizationB}, 'water', 'PERM', 'ManagementCompany', 'Водоканал', 'Active', false)");

        await AddFacilityAsync(dbContext, FacilityA, OrganizationA, "ApartmentBuilding", BaseLatitude, BaseLongitude);
        await AddFacilityAsync(dbContext, FacilityB, OrganizationB, "Road", BaseLatitude, BaseLongitude + 0.00015);

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into projection_state (scope, version, checksum, synced_at, row_count) values ('Facilities', 1, 'test', now(), 2)");
    }

    private static async Task AddFacilityAsync(
        DispatchDbContext dbContext,
        Guid facilityId,
        Guid organizationId,
        string assetKindCode,
        double latitude,
        double longitude)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into facility_projection (id, city_code, asset_kind_code, name, latitude, longitude, location, is_active) values ({facilityId}, 'PERM', {assetKindCode}, 'Объект', {latitude}, {longitude}, ST_SetSRID(ST_MakePoint({longitude}, {latitude}), 4326), true)");
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into facility_responsibility_projection (facility_id, category_code, valid_from, organization_id, priority, valid_to) values ({facilityId}, 'WATER', now() - interval '1 hour', {organizationId}, 0, null)");
    }
}
