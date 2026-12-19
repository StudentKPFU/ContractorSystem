namespace DispatchService.Application.Routing;

/// <summary>Расстояние между точками на поверхности Земли.</summary>
public static class GeoDistance
{
    private const double EarthRadiusMeters = 6_371_000d;

    /// <summary>Считает расстояние по формуле гаверсинусов.</summary>
    /// <param name="latitude1">Широта первой точки, градусы.</param>
    /// <param name="longitude1">Долгота первой точки, градусы.</param>
    /// <param name="latitude2">Широта второй точки, градусы.</param>
    /// <param name="longitude2">Долгота второй точки, градусы.</param>
    /// <returns>Расстояние в метрах.</returns>
    public static double CalculateMeters(
        double latitude1,
        double longitude1,
        double latitude2,
        double longitude2)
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
