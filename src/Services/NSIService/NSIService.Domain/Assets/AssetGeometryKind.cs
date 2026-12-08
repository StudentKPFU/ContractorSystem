namespace NSIService.Domain.Assets;

/// <summary>
/// Вид геометрии объекта инфраструктуры.
/// </summary>
public enum AssetGeometryKind
{
    /// <summary>Точечный объект: лифт, светофор, колодец.</summary>
    Point,

    /// <summary>Линейный объект: участок дороги, труба.</summary>
    LineString,

    /// <summary>Площадной объект: двор, газон.</summary>
    Polygon,

    /// <summary>Набор площадей: квартал, несколько дворов.</summary>
    MultiPolygon,
}
