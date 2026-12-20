using Contracts.Messaging.Outbox;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;
using NSIService.Application.Catalog;
using NSIService.Domain.Assets;
using NSIService.Domain.Catalog;
using NSIService.Domain.Cities;
using NSIService.Domain.Organizations;
using NSIService.Infrastructure.Catalog;
using NSIService.Infrastructure.Persistence;
using Xunit;

namespace Integration.Tests.Nsi;

/// <summary>
/// Публикация версий справочников и выдача снимков на настоящем PostgreSQL.
/// </summary>
/// <remarks>
/// Каждый тест работает в собственной базе контейнера: миграции NSI создают <c>outbox</c>,
/// а данные тестов не пересекаются.
/// </remarks>
[Collection(NsiCollection.Name)]
public sealed class CatalogPublishTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

    private NsiDbContext _dbContext = default!;
    private CatalogVersionPublisher _publisher = default!;
    private CatalogSnapshotService _snapshotService = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"nsi_{Guid.NewGuid():N}",
            CancellationToken.None);

        var options = new DbContextOptionsBuilder<NsiDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options;

        _dbContext = new NsiDbContext(options);
        await _dbContext.Database.MigrateAsync();

        var snapshotSource = new CatalogSnapshotSource(_dbContext);
        _publisher = new CatalogVersionPublisher(_dbContext, new OutboxWriter(_dbContext), snapshotSource);
        _snapshotService = new CatalogSnapshotService(_dbContext, snapshotSource);
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _dbContext.DisposeAsync();

    [Fact]
    public async Task Publish_CreatesVersionAndOutboxEvent()
    {
        await SeedCityAsync();

        var result = await _publisher.PublishAsync(CatalogScopes.Cities, Actor(), CancellationToken.None);

        Assert.Equal("Cities", result.Scope);
        Assert.Equal(1, result.CatalogVersion);
        Assert.False(string.IsNullOrWhiteSpace(result.Checksum));
        Assert.Equal(1, result.ItemCount);

        var version = await _dbContext.CatalogVersions.AsNoTracking().SingleAsync();
        Assert.Equal("Cities", version.Scope);
        Assert.Equal(1, version.VersionNumber);
        Assert.Equal(result.Checksum, version.Checksum);
        Assert.Equal("admin", version.PublishedBy);

        var outbox = await _dbContext.Outbox.AsNoTracking().SingleAsync();
        Assert.Equal("CatalogVersionPublished", outbox.EventType);
        Assert.Equal(AggregateTypes.CatalogScope, outbox.AggregateType);
        Assert.Equal("Cities", outbox.AggregateId);
        Assert.Equal(0, outbox.Attempts);
        Assert.Null(outbox.PublishedAt);
        Assert.Contains(result.Checksum, outbox.Payload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Publish_Twice_IncrementsVersion()
    {
        await SeedCityAsync();

        var first = await _publisher.PublishAsync(CatalogScopes.Cities, Actor(), CancellationToken.None);
        var second = await _publisher.PublishAsync(CatalogScopes.Cities, Actor(), CancellationToken.None);

        Assert.Equal(1, first.CatalogVersion);
        Assert.Equal(2, second.CatalogVersion);
        Assert.Equal(2, await _dbContext.CatalogVersions.CountAsync());
        Assert.Equal(2, await _dbContext.Outbox.CountAsync());
    }

    [Fact]
    public async Task Publish_Facilities_StampsCatalogVersionOnFacility()
    {
        var facility = await SeedFacilityAsync();

        var result = await _publisher.PublishAsync(CatalogScopes.Facilities, Actor(), CancellationToken.None);

        var stored = await _dbContext.Facilities.AsNoTracking().SingleAsync(item => item.Id == facility.Id);
        var version = await _dbContext.CatalogVersions.AsNoTracking().SingleAsync();

        Assert.Equal(version.Id, stored.CatalogVersionId);
        Assert.Equal(1, result.CatalogVersion);
    }

    [Fact]
    public async Task Snapshot_ReturnsSameChecksumAsPublishedVersion()
    {
        await SeedCityAsync();
        var published = await _publisher.PublishAsync(CatalogScopes.Cities, Actor(), CancellationToken.None);

        var snapshot = await _snapshotService.GetAsync(CatalogScopes.Cities, version: null, CancellationToken.None);

        Assert.Equal("Cities", snapshot.Scope);
        Assert.Equal(published.CatalogVersion, snapshot.CatalogVersion);
        Assert.Equal(published.Checksum, snapshot.Checksum);
        Assert.NotNull(snapshot.Cities);
        Assert.Single(snapshot.Cities!);
        Assert.Null(snapshot.Facilities);
    }

    [Fact]
    public async Task Snapshot_WithStaleVersion_ThrowsConflict()
    {
        await SeedCityAsync();
        await _publisher.PublishAsync(CatalogScopes.Cities, Actor(), CancellationToken.None);
        await _publisher.PublishAsync(CatalogScopes.Cities, Actor(), CancellationToken.None);

        var exception = await Assert.ThrowsAsync<CatalogVersionConflictException>(
            () => _snapshotService.GetAsync(CatalogScopes.Cities, 1, CancellationToken.None));

        Assert.Contains("устарела", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Snapshot_BeforeFirstPublish_ThrowsNotPublished()
    {
        await Assert.ThrowsAsync<CatalogNotPublishedException>(
            () => _snapshotService.GetAsync(CatalogScopes.Cities, version: null, CancellationToken.None));
    }

    [Fact]
    public async Task Snapshot_ForUnknownScope_ThrowsNotSupported()
    {
        await Assert.ThrowsAsync<CatalogScopeNotSupportedException>(
            () => _snapshotService.GetAsync("Unknown", version: null, CancellationToken.None));

        await Assert.ThrowsAsync<CatalogScopeNotSupportedException>(
            () => _publisher.PublishAsync("Unknown", Actor(), CancellationToken.None));
    }

    [Fact]
    public async Task Snapshot_AfterDataChange_ThrowsConflictUntilRepublished()
    {
        await SeedCityAsync();
        await _publisher.PublishAsync(CatalogScopes.Cities, Actor(), CancellationToken.None);

        _dbContext.Cities.Add(City.Create(Guid.CreateVersion7(), "MSK", "Москва", "Europe/Moscow"));
        await _dbContext.SaveChangesAsync();

        await Assert.ThrowsAsync<CatalogVersionConflictException>(
            () => _snapshotService.GetAsync(CatalogScopes.Cities, version: null, CancellationToken.None));

        await _publisher.PublishAsync(CatalogScopes.Cities, Actor(), CancellationToken.None);

        var snapshot = await _snapshotService.GetAsync(CatalogScopes.Cities, version: null, CancellationToken.None);
        Assert.Equal(2, snapshot.Cities!.Count);
    }

    [Fact]
    public async Task Snapshot_Facilities_ReturnsGeometryAndRepresentativePoint()
    {
        var city = City.Create(
            Guid.CreateVersion7(),
            "KZN",
            "Казань",
            "Europe/Moscow",
            GeometryFromWkt("MULTIPOLYGON(((49.18 55.74, 49.19 55.74, 49.19 55.75, 49.18 55.75, 49.18 55.74)))"));
        var assetKind = AssetKind.Create("ApartmentBuilding", "Жилой дом", AssetGeometryKind.Polygon, "ЖКХ", hasFloors: true);
        var street = Street.Create(
            Guid.CreateVersion7(),
            city.Id,
            "Академика Парина",
            "улица Академика Парина",
            GeometryFromWkt("LINESTRING(49.18 55.742, 49.19 55.742)"));
        var facility = Facility.Create(
            Guid.CreateVersion7(),
            city.Id,
            assetKind.Code,
            "Дом 1",
            Now,
            description: "Тестовый дом",
            lengthMeters: 12.5m,
            areaSqm: 345.6m,
            floors: 5,
            yearBuilt: 2013,
            streetId: street.Id,
            shape: GeometryFromWkt("POLYGON((49.184 55.742, 49.186 55.742, 49.186 55.744, 49.184 55.744, 49.184 55.742))"));

        _dbContext.Cities.Add(city);
        _dbContext.AssetKinds.Add(assetKind);
        _dbContext.Streets.Add(street);
        _dbContext.Facilities.Add(facility);
        await _dbContext.SaveChangesAsync();

        await _publisher.PublishAsync(CatalogScopes.Cities, Actor(), CancellationToken.None);
        var cities = await _snapshotService.GetAsync(CatalogScopes.Cities, null, CancellationToken.None);
        await _publisher.PublishAsync(CatalogScopes.Facilities, Actor(), CancellationToken.None);
        var snapshot = await _snapshotService.GetAsync(CatalogScopes.Facilities, null, CancellationToken.None);

        var cityItem = Assert.Single(cities.Cities!);
        var streetItem = Assert.Single(snapshot.Streets!);
        var facilityItem = Assert.Single(snapshot.Facilities!);

        Assert.IsType<MultiPolygon>(Decode(cityItem.BoundaryWkb));
        Assert.IsType<LineString>(Decode(streetItem.CenterlineWkb));
        Assert.IsType<Polygon>(Decode(facilityItem.GeometryWkb));
        Assert.Equal("Тестовый дом", facilityItem.Description);
        Assert.Equal(12.5m, facilityItem.LengthMeters);
        Assert.Equal(345.6m, facilityItem.AreaSqm);
        Assert.Equal(5, facilityItem.Floors);
        Assert.Equal(2013, facilityItem.YearBuilt);
        Assert.InRange(facilityItem.Latitude!.Value, 55.742, 55.744);
        Assert.InRange(facilityItem.Longitude!.Value, 49.184, 49.186);
    }

    [Fact]
    public async Task Publish_CoverageAreas_ReturnsGeometryAndStampsVersion()
    {
        var city = await SeedCityAsync();
        var organizationType = OrganizationType.Create("ManagementCompany", "УК", canOwnCoverage: true, canReceiveFromDispatch: true);
        var organization = Organization.Create(
            Guid.CreateVersion7(),
            "ald",
            city.Id,
            organizationType.Code,
            "ООО «АЛД»",
            Now);
        var category = IncidentCategory.Create(Guid.CreateVersion7(), "WATER", "Авария водоснабжения");
        var coverageArea = CoverageArea.Create(
            Guid.CreateVersion7(),
            city.Id,
            organization.Id,
            "Зона водоснабжения",
            GeometryFromWkt("POLYGON((49.18 55.74, 49.19 55.74, 49.19 55.75, 49.18 55.75, 49.18 55.74))"),
            Now,
            priority: 2);
        coverageArea.AddCategory(category.Code);

        _dbContext.OrganizationTypes.Add(organizationType);
        _dbContext.Organizations.Add(organization);
        _dbContext.IncidentCategories.Add(category);
        _dbContext.CoverageAreas.Add(coverageArea);
        await _dbContext.SaveChangesAsync();

        var published = await _publisher.PublishAsync(CatalogScopes.CoverageAreas, Actor(), CancellationToken.None);
        var snapshot = await _snapshotService.GetAsync(CatalogScopes.CoverageAreas, null, CancellationToken.None);
        var stored = await _dbContext.CoverageAreas.AsNoTracking().SingleAsync();
        var version = await _dbContext.CatalogVersions.AsNoTracking().SingleAsync();

        var item = Assert.Single(snapshot.CoverageAreas!);
        Assert.Equal(coverageArea.Id, item.Id);
        Assert.Equal(organization.Id, item.OrganizationId);
        Assert.Equal(2, item.Priority);
        Assert.Equal(["WATER"], item.Categories);
        Assert.IsType<Polygon>(Decode(item.ShapeWkb));
        Assert.Equal(version.Id, stored.CatalogVersionId);
        Assert.Equal(1, published.ItemCount);
    }

    private static Geometry GeometryFromWkt(string wkt)
    {
        var geometry = new WKTReader().Read(wkt);
        geometry.SRID = 4326;
        return geometry;
    }

    private static Geometry? Decode(string? wkb)
    {
        Assert.NotNull(wkb);
        var geometry = new WKBReader().Read(Convert.FromBase64String(wkb));
        Assert.Equal(4326, geometry.SRID);
        return geometry;
    }

    private static CatalogActor Actor() => new(Guid.CreateVersion7(), "admin", "CityAdmin");

    private async Task<City> SeedCityAsync()
    {
        var city = City.Create(Guid.CreateVersion7(), "PERM", "Пермь", "Asia/Yekaterinburg");
        _dbContext.Cities.Add(city);
        await _dbContext.SaveChangesAsync();

        return city;
    }

    private async Task<Facility> SeedFacilityAsync()
    {
        var city = await SeedCityAsync();

        var assetKind = AssetKind.Create("ApartmentBuilding", "Жилой дом", AssetGeometryKind.Point, "ЖКХ", hasFloors: true);
        var street = Street.Create(Guid.CreateVersion7(), city.Id, "Ленина", "улица Ленина");

        _dbContext.AssetKinds.Add(assetKind);
        _dbContext.Streets.Add(street);

        var facility = Facility.Create(
            Guid.CreateVersion7(),
            city.Id,
            assetKind.Code,
            "Дом по адресу Ленина, 1",
            Now,
            streetId: street.Id);

        _dbContext.Facilities.Add(facility);
        await _dbContext.SaveChangesAsync();

        return facility;
    }
}
