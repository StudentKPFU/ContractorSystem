using Contracts.Nsi;
using DispatchService.Infrastructure.Catalog;
using DispatchService.Infrastructure.Persistence;
using DispatchService.Infrastructure.Projections;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;
using NSIService.Application.Catalog;
using Xunit;

namespace Integration.Tests.Nsi;

/// <summary>
/// Применение снимка NSI к проекциям Dispatch на настоящем PostgreSQL.
/// </summary>
/// <remarks>
/// Клиент NSI подменяется заглушкой: проверяется логика применения, версий и замены строк,
/// а не транспорт. Транспорт проверяется отдельно на живом стенде.
/// </remarks>
[Collection(NsiCollection.Name)]
public sealed class NsiProjectionSyncTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly DateTimeOffset PublishedAt = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private DispatchDbContext _dbContext = default!;
    private FakeSnapshotClient _client = default!;
    private NsiProjectionSynchronizer _synchronizer = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_nsi_{Guid.NewGuid():N}",
            CancellationToken.None);

        var options = new DbContextOptionsBuilder<DispatchDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options;

        _dbContext = new DispatchDbContext(options);
        await _dbContext.Database.MigrateAsync();

        _client = new FakeSnapshotClient();
        _synchronizer = new NsiProjectionSynchronizer(_dbContext, _client, NullLogger<NsiProjectionSynchronizer>.Instance);
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _dbContext.DisposeAsync();

    [Fact]
    public async Task Synchronize_AppliesCitiesAndState()
    {
        _client.Set(CitiesSnapshot(1, ("PERM", "Пермь"), ("MSK", "Москва")));

        var changed = await _synchronizer.SynchronizeAsync(NsiCatalogScopes.Cities, CancellationToken.None);
        await _dbContext.SaveChangesAsync();

        Assert.True(changed);
        Assert.Equal(2, await _dbContext.CityProjections.CountAsync());

        var state = await _dbContext.ProjectionStates.AsNoTracking().SingleAsync();
        Assert.Equal(NsiCatalogScopes.Cities, state.Scope);
        Assert.Equal(1, state.Version);
        Assert.Equal("checksum-1", state.Checksum);
        Assert.Equal(2, state.RowCount);
    }

    [Fact]
    public async Task Synchronize_SkipsWhenVersionIsNotNewer()
    {
        _client.Set(CitiesSnapshot(1, ("PERM", "Пермь")));

        await _synchronizer.SynchronizeAsync(NsiCatalogScopes.Cities, CancellationToken.None);
        await _dbContext.SaveChangesAsync();

        var changed = await _synchronizer.SynchronizeAsync(NsiCatalogScopes.Cities, CancellationToken.None);

        Assert.False(changed);
        Assert.Equal(1, await _dbContext.CityProjections.CountAsync());
    }

    [Fact]
    public async Task Synchronize_ReplacesRemovedRows()
    {
        _client.Set(CitiesSnapshot(1, ("PERM", "Пермь"), ("MSK", "Москва")));
        await _synchronizer.SynchronizeAsync(NsiCatalogScopes.Cities, CancellationToken.None);
        await _dbContext.SaveChangesAsync();

        _client.Set(CitiesSnapshot(2, ("PERM", "Пермь")));
        await _synchronizer.SynchronizeAsync(NsiCatalogScopes.Cities, CancellationToken.None);
        await _dbContext.SaveChangesAsync();

        var cities = await _dbContext.CityProjections.AsNoTracking().Select(city => city.Code).ToListAsync();

        Assert.Equal(["PERM"], cities);
        Assert.Equal(2, (await _dbContext.ProjectionStates.AsNoTracking().SingleAsync()).Version);
    }

    [Fact]
    public async Task Synchronize_Facilities_ReplacesEveryScopeTable()
    {
        var facilityId = Guid.CreateVersion7();
        _client.Set(FacilitiesSnapshot(1, facilityId, extraFacility: true));

        await _synchronizer.SynchronizeAsync(NsiCatalogScopes.Facilities, CancellationToken.None);
        await _dbContext.SaveChangesAsync();

        Assert.Equal(2, await _dbContext.FacilityProjections.CountAsync());
        Assert.Equal(1, await _dbContext.AssetKindProjections.CountAsync());
        Assert.Equal(1, await _dbContext.StreetProjections.CountAsync());
        Assert.Equal(2, await _dbContext.FacilityAddressProjections.CountAsync());
        Assert.Equal(1, await _dbContext.FacilityResponsibilityProjections.CountAsync());

        _client.Set(FacilitiesSnapshot(2, facilityId, extraFacility: false));
        await _synchronizer.SynchronizeAsync(NsiCatalogScopes.Facilities, CancellationToken.None);
        await _dbContext.SaveChangesAsync();

        Assert.Equal(1, await _dbContext.FacilityProjections.CountAsync());
        Assert.Equal(1, await _dbContext.FacilityAddressProjections.CountAsync());
    }

    [Fact]
    public async Task Synchronize_Facilities_DecodesGeometryAndAttributes()
    {
        var facilityId = Guid.CreateVersion7();
        var streetId = Guid.CreateVersion7();
        var shape = GeometryFromWkt("POLYGON((49.18 55.74, 49.19 55.74, 49.19 55.75, 49.18 55.75, 49.18 55.74))");
        var centerline = GeometryFromWkt("LINESTRING(49.18 55.742, 49.19 55.742)");

        _client.Set(new NsiSnapshot(
            NsiCatalogScopes.Facilities,
            1,
            "checksum-1",
            PublishedAt,
            [],
            [],
            [],
            [new NsiAssetKind("ApartmentBuilding", "Жилой дом", "Polygon", "ЖКХ", true, false, true)],
            [new NsiStreet(streetId, "KZN", "Академика Парина", "улица Академика Парина", true, WkbCodec.Encode(centerline))],
            [new NsiFacility(
                facilityId,
                "KZN",
                "ApartmentBuilding",
                null,
                "Дом 1",
                streetId,
                null,
                null,
                null,
                true,
                WkbCodec.Encode(shape),
                "Тестовый дом",
                12.5m,
                345.6m,
                5,
                2013)],
            [],
            [],
            [],
            [],
            [],
            []));

        await _synchronizer.SynchronizeAsync(NsiCatalogScopes.Facilities, CancellationToken.None);
        await _dbContext.SaveChangesAsync();

        var facility = await _dbContext.FacilityProjections.AsNoTracking().SingleAsync();
        var street = await _dbContext.StreetProjections.AsNoTracking().SingleAsync();

        Assert.IsType<Polygon>(facility.Shape);
        Assert.Equal(4326, facility.Shape!.SRID);
        Assert.Equal("Тестовый дом", facility.Description);
        Assert.Equal(12.5m, facility.LengthMeters);
        Assert.Equal(345.6m, facility.AreaSqm);
        Assert.Equal(5, facility.Floors);
        Assert.Equal(2013, facility.YearBuilt);
        Assert.IsType<LineString>(street.Centerline);
        Assert.Equal(4326, street.Centerline!.SRID);
    }

    [Fact]
    public async Task Synchronize_CoverageAreas_DecodesGeometryAndCategories()
    {
        var areaId = Guid.CreateVersion7();
        var organizationId = Guid.CreateVersion7();
        var shape = GeometryFromWkt("POLYGON((49.18 55.74, 49.19 55.74, 49.19 55.75, 49.18 55.75, 49.18 55.74))");

        _client.Set(EmptySnapshot(NsiCatalogScopes.CoverageAreas, 1) with
        {
            CoverageAreas =
            [
                new NsiCoverageArea(
                    areaId,
                    "KZN",
                    organizationId,
                    "Зона водоснабжения",
                    WkbCodec.Encode(shape),
                    2,
                    false,
                    ["WATER", "HEAT"],
                    PublishedAt,
                    null),
            ],
        });

        await _synchronizer.SynchronizeAsync(NsiCatalogScopes.CoverageAreas, CancellationToken.None);
        await _dbContext.SaveChangesAsync();

        var area = await _dbContext.CoverageAreaProjections.AsNoTracking().SingleAsync();
        var categories = await _dbContext.CoverageAreaCategoryProjections
            .AsNoTracking()
            .OrderBy(category => category.CategoryCode)
            .Select(category => category.CategoryCode)
            .ToListAsync();

        Assert.IsType<Polygon>(area.Shape);
        Assert.Equal(4326, area.Shape!.SRID);
        Assert.Equal(organizationId, area.OrganizationId);
        Assert.Equal(2, area.Priority);
        Assert.False(area.CoversAllCategories);
        Assert.Equal(["HEAT", "WATER"], categories);
    }

    private static Geometry GeometryFromWkt(string wkt)
    {
        var geometry = new WKTReader().Read(wkt);
        geometry.SRID = 4326;
        return geometry;
    }

    [Fact]
    public async Task Synchronize_UnknownScope_IsSkipped()
    {
        var changed = await _synchronizer.SynchronizeAsync("Unknown", CancellationToken.None);

        Assert.False(changed);
        Assert.Empty(await _dbContext.ProjectionStates.ToListAsync());
    }

    [Fact]
    public async Task SynchronizeAll_ContinuesAfterFailedScope()
    {
        _client.Set(CitiesSnapshot(1, ("PERM", "Пермь")));
        _client.Set(FacilitiesSnapshot(1, Guid.CreateVersion7(), extraFacility: false));
        _client.FailFor(NsiCatalogScopes.Categories);

        await _synchronizer.SynchronizeAllAsync(CancellationToken.None);
        await _dbContext.SaveChangesAsync();

        Assert.Equal(1, await _dbContext.CityProjections.CountAsync());
        Assert.Equal(1, await _dbContext.FacilityProjections.CountAsync());
        var scopes = await _dbContext.ProjectionStates.Select(state => state.Scope).ToListAsync();

        Assert.DoesNotContain(NsiCatalogScopes.Categories, scopes);
    }

    private static NsiSnapshot CitiesSnapshot(long version, params (string Code, string Name)[] cities)
        => EmptySnapshot(NsiCatalogScopes.Cities, version) with
        {
            Cities = [.. cities.Select(city => new NsiCity(city.Code, city.Name, "Asia/Yekaterinburg", true))],
        };

    private static NsiSnapshot FacilitiesSnapshot(long version, Guid facilityId, bool extraFacility)
    {
        var facilities = new List<NsiFacility>
        {
            new(facilityId, "PERM", "ApartmentBuilding", null, "Дом 1", null, null, null, null, true),
        };

        var addresses = new List<NsiAddress>
        {
            new(facilityId, "Ленина", "1", null, null, null, true),
        };

        if (extraFacility)
        {
            var second = Guid.CreateVersion7();
            facilities.Add(new NsiFacility(second, "PERM", "ApartmentBuilding", null, "Дом 2", null, null, null, null, true));
            addresses.Add(new NsiAddress(second, "Ленина", "3", null, null, null, true));
        }

        return EmptySnapshot(NsiCatalogScopes.Facilities, version) with
        {
            AssetKinds = [new NsiAssetKind("ApartmentBuilding", "Жилой дом", "Point", "ЖКХ", true, false, true)],
            Streets = [new NsiStreet(Guid.CreateVersion7(), "PERM", "Ленина", "улица Ленина", true)],
            Facilities = facilities,
            Addresses = addresses,
            Responsibilities =
            [
                new NsiResponsibility(
                    facilityId,
                    "WATER",
                    Guid.CreateVersion7(),
                    0,
                    PublishedAt,
                    null),
            ],
        };
    }

    private static NsiSnapshot EmptySnapshot(string scope, long version) => new(
        scope,
        version,
        $"checksum-{version}",
        PublishedAt,
        [],
        [],
        [],
        [],
        [],
        [],
        [],
        [],
        [],
        [],
        [],
        []);

    private sealed class FakeSnapshotClient : INsiSnapshotClient
    {
        private readonly Dictionary<string, NsiSnapshot> _snapshots = new(StringComparer.Ordinal);
        private readonly HashSet<string> _failingScopes = new(StringComparer.Ordinal);

        public void Set(NsiSnapshot snapshot) => _snapshots[snapshot.Scope] = snapshot;

        public void FailFor(string scope) => _failingScopes.Add(scope);

        public Task<NsiCatalogVersion> GetVersionAsync(string scope, CancellationToken cancellationToken)
        {
            if (_failingScopes.Contains(scope))
            {
                throw new InvalidOperationException($"NSI недоступен для {scope}.");
            }

            var snapshot = _snapshots[scope];

            return Task.FromResult(
                new NsiCatalogVersion(snapshot.Scope, snapshot.Version, snapshot.Checksum, snapshot.PublishedAt));
        }

        public Task<NsiSnapshot> GetSnapshotAsync(string scope, long version, CancellationToken cancellationToken)
            => Task.FromResult(_snapshots[scope]);
    }
}
