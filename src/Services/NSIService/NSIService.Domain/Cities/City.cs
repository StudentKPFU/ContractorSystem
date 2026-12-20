using NetTopologySuite.Geometries;

namespace NSIService.Domain.Cities;

/// <summary>
/// Город — верхняя граница справочников: организации, объекты, зоны и нормативы привязаны к городу.
/// </summary>
/// <remarks>
/// В MVP город один (ADR-014), но модель готова к мультигороду: все связи идут через <see cref="Id"/>,
/// а <see cref="Code"/> — читаемый код для внешних систем и seed-скриптов.
/// </remarks>
public sealed class City
{
    private City()
    {
    }

    private City(Guid id, string code, string name, string timezone, Geometry? boundary)
    {
        Id = id;
        Code = code;
        Name = name;
        Timezone = timezone;
        Boundary = boundary;
        IsActive = true;
    }

    /// <summary>Идентификатор города.</summary>
    public Guid Id { get; private set; }

    /// <summary>Читаемый код города, уникальный в пределах системы.</summary>
    public string Code { get; private set; } = string.Empty;

    /// <summary>Наименование города.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Часовой пояс IANA, например <c>Europe/Moscow</c>.</summary>
    public string Timezone { get; private set; } = string.Empty;

    /// <summary>Граница города (PostGIS, WGS84); необязательна.</summary>
    public Geometry? Boundary { get; private set; }

    /// <summary>Признак того, что город используется в справочниках.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Создаёт город.</summary>
    /// <param name="id">Идентификатор города.</param>
    /// <param name="code">Читаемый код.</param>
    /// <param name="name">Наименование.</param>
    /// <param name="timezone">Часовой пояс IANA.</param>
    /// <param name="boundary">Граница города в WGS84; необязательна.</param>
    /// <returns>Новый город.</returns>
    public static City Create(Guid id, string code, string name, string timezone, Geometry? boundary = null)
        => new(
            Guard.NotEmpty(id, nameof(id)),
            Guard.NotEmpty(code, nameof(code), 32),
            Guard.NotEmpty(name, nameof(name), 200),
            Guard.NotEmpty(timezone, nameof(timezone), 64),
            GeometryGuard.Optional(boundary, nameof(boundary), typeof(Polygon), typeof(MultiPolygon)));

    /// <summary>Выводит город из справочников.</summary>
    public void Deactivate() => IsActive = false;
}
