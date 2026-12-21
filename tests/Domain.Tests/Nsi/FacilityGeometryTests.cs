using NetTopologySuite.Geometries;
using NetTopologySuite.IO;
using NSIService.Domain.Assets;
using NSIService.Domain.Cities;
using Xunit;

namespace Domain.Tests.Nsi;

/// <summary>
/// Инварианты геометрии объектов, улиц и города: SRID 4326 и допустимые типы.
/// </summary>
public sealed class FacilityGeometryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Facility_Create_AcceptsPolygonShape()
    {
        var city = City.Create(Guid.CreateVersion7(), "KZN", "Казань", "Europe/Moscow");

        var facility = Facility.Create(
            Guid.CreateVersion7(),
            city.Id,
            "ApartmentBuilding",
            "Дом 1",
            Now,
            shape: Geometry("POLYGON((49.18 55.74, 49.19 55.74, 49.19 55.75, 49.18 55.75, 49.18 55.74))"));

        Assert.IsType<Polygon>(facility.Shape);
        Assert.Equal(4326, facility.Shape!.SRID);
    }

    [Fact]
    public void Facility_Create_RejectsGeometryWithoutSrid()
    {
        var geometry = Geometry("POINT(49.18 55.74)");
        geometry.SRID = 0;

        Assert.Throws<ArgumentOutOfRangeException>(() => Facility.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "Lift",
            "Лифт",
            Now,
            shape: geometry));
    }

    [Fact]
    public void City_Create_RejectsPointBoundary()
    {
        Assert.Throws<ArgumentException>(() => City.Create(
            Guid.CreateVersion7(),
            "KZN",
            "Казань",
            "Europe/Moscow",
            Geometry("POINT(49.18 55.74)")));
    }

    [Fact]
    public void Street_Create_AcceptsLineCenterline()
    {
        var street = Street.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "Академика Парина",
            centerline: Geometry("LINESTRING(49.18 55.742, 49.19 55.742)"));

        Assert.IsType<LineString>(street.Centerline);
    }

    private static Geometry Geometry(string wkt)
    {
        var geometry = new WKTReader().Read(wkt);
        geometry.SRID = 4326;
        return geometry;
    }
}
