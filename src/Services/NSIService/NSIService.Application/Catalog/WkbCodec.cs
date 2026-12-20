using NetTopologySuite.Geometries;
using NetTopologySuite.IO;

namespace NSIService.Application.Catalog;

/// <summary>
/// Кодирование геометрий для снимков справочников.
/// </summary>
/// <remarks>
/// Геометрия передаётся в EWKB (base64): формат компактнее GeoJSON, не теряет SRID и
/// читается NetTopologySuite на стороне потребителей (ADR-003, снимки NSI).
/// </remarks>
public static class WkbCodec
{
    /// <summary>Кодирует геометрию в base64-строку EWKB.</summary>
    /// <param name="geometry">Геометрия или <c>null</c>.</param>
    /// <returns>Base64-строка EWKB или <c>null</c>.</returns>
    public static string? Encode(Geometry? geometry)
    {
        if (geometry is null)
        {
            return null;
        }

        var writer = new WKBWriter(ByteOrder.LittleEndian, handleSRID: true);
        return Convert.ToBase64String(writer.Write(geometry));
    }
}
