using NetTopologySuite.Geometries;
using NetTopologySuite.IO;

namespace DispatchService.Infrastructure.Catalog;

/// <summary>
/// Декодирует геометрии, полученные в снимке NSI в формате base64 EWKB.
/// </summary>
/// <remarks>
/// NSI передаёт геометрию в EWKB (base64): так сохраняются тип и SRID, а Dispatch
/// раскладывает её в колонки PostGIS без потери точности.
/// </remarks>
internal static class WkbCodec
{
    /// <summary>Декодирует строку base64 EWKB в геометрию NetTopologySuite.</summary>
    /// <param name="value">Строка base64 или <c>null</c>/пустая строка.</param>
    /// <returns>Геометрия с SRID 4326 или <c>null</c>.</returns>
    public static Geometry? Decode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var reader = new WKBReader();
        var geometry = reader.Read(Convert.FromBase64String(value));
        if (geometry.SRID == 0)
        {
            geometry.SRID = 4326;
        }

        return geometry;
    }
}
