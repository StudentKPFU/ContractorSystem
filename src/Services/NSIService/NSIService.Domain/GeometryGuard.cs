using NetTopologySuite.Geometries;

namespace NSIService.Domain;

/// <summary>
/// Проверки геометрий объектов справочников.
/// </summary>
/// <remarks>
/// Геометрии хранятся в WGS84 (SRID 4326). Допустимый набор типов задаётся вызывающей
/// стороной: для объекта — все пять поддерживаемых видов, для улицы — линии, для города и
/// зон — площадные геометрии.
/// </remarks>
internal static class GeometryGuard
{
    /// <summary>Проверяет обязательную геометрию.</summary>
    /// <param name="geometry">Проверяемая геометрия.</param>
    /// <param name="paramName">Имя параметра для сообщения об ошибке.</param>
    /// <param name="allowedTypes">Допустимые типы NetTopologySuite.</param>
    /// <returns>Исходная геометрия.</returns>
    public static Geometry Required(Geometry? geometry, string paramName, params Type[] allowedTypes)
    {
        ArgumentNullException.ThrowIfNull(geometry, paramName);

        return Optional(geometry, paramName, allowedTypes)!;
    }

    /// <summary>Проверяет необязательную геометрию и возвращает её без изменений.</summary>
    /// <param name="geometry">Проверяемая геометрия или <c>null</c>.</param>
    /// <param name="paramName">Имя параметра для сообщения об ошибке.</param>
    /// <param name="allowedTypes">Допустимые типы NetTopologySuite.</param>
    /// <returns>Исходная геометрия или <c>null</c>.</returns>
    public static Geometry? Optional(Geometry? geometry, string paramName, params Type[] allowedTypes)
    {
        if (geometry is null)
        {
            return null;
        }

        if (geometry.IsEmpty)
        {
            throw new ArgumentException("Геометрия не может быть пустой.", paramName);
        }

        if (geometry.SRID != 4326)
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                geometry.SRID,
                "Геометрия должна быть в системе координат WGS84 (SRID 4326).");
        }

        if (allowedTypes.Length > 0 && !allowedTypes.Any(type => type.IsInstanceOfType(geometry)))
        {
            throw new ArgumentException(
                $"Недопустимый тип геометрии '{geometry.GeometryType}'.",
                paramName);
        }

        return geometry;
    }
}
