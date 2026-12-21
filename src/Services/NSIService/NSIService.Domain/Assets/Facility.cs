using NetTopologySuite.Geometries;

namespace NSIService.Domain.Assets;

/// <summary>
/// Объект инфраструктуры: дом, участок дороги, труба, лифт.
/// </summary>
/// <remarks>
/// Модель плоская (ADR-005): иерархии нет, связь с объектом-контейнером задаётся мягкой ссылкой
/// <see cref="ParentRefId"/> без внешнего ключа. Ответственность организации задаётся отдельно
/// (<see cref="FacilityResponsibility"/>) и приоритетнее зоны обслуживания (ADR-004).
/// Геометрия хранится в PostGIS: по ней маршрутизатор ищет объект рядом с обращением.
/// </remarks>
public sealed class Facility
{
    private Facility()
    {
    }

    private Facility(
        Guid id,
        Guid cityId,
        string assetKindCode,
        Guid? parentRefId,
        string name,
        string? description,
        decimal? lengthMeters,
        decimal? areaSqm,
        int? floors,
        int? yearBuilt,
        Guid? streetId,
        string? locationText,
        Guid? catalogVersionId,
        Geometry? shape,
        bool isActive,
        DateTimeOffset updatedAt)
    {
        Id = id;
        CityId = cityId;
        AssetKindCode = assetKindCode;
        ParentRefId = parentRefId;
        Name = name;
        Description = description;
        LengthMeters = lengthMeters;
        AreaSqm = areaSqm;
        Floors = floors;
        YearBuilt = yearBuilt;
        StreetId = streetId;
        LocationText = locationText;
        CatalogVersionId = catalogVersionId;
        Shape = shape;
        IsActive = isActive;
        UpdatedAt = updatedAt;
    }

    /// <summary>Идентификатор объекта.</summary>
    public Guid Id { get; private set; }

    /// <summary>Город.</summary>
    public Guid CityId { get; private set; }

    /// <summary>Код вида объекта.</summary>
    public string AssetKindCode { get; private set; } = string.Empty;

    /// <summary>Мягкая ссылка на объект-контейнер, иерархии не образует.</summary>
    public Guid? ParentRefId { get; private set; }

    /// <summary>Наименование объекта.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Описание объекта.</summary>
    public string? Description { get; private set; }

    /// <summary>Протяжённость для линейных объектов, метры.</summary>
    public decimal? LengthMeters { get; private set; }

    /// <summary>Площадь для площадных объектов, квадратные метры.</summary>
    public decimal? AreaSqm { get; private set; }

    /// <summary>Этажность, только если применима к виду объекта.</summary>
    public int? Floors { get; private set; }

    /// <summary>Год постройки.</summary>
    public int? YearBuilt { get; private set; }

    /// <summary>Улица адресной привязки.</summary>
    public Guid? StreetId { get; private set; }

    /// <summary>Текстовое описание расположения.</summary>
    public string? LocationText { get; private set; }

    /// <summary>Версия каталога, в которой объект опубликован.</summary>
    public Guid? CatalogVersionId { get; private set; }

    /// <summary>Геометрия объекта (PostGIS, WGS84): точка, линия, мультилиния, полигон или мультиполигон.</summary>
    public Geometry? Shape { get; private set; }

    /// <summary>Признак использования объекта в справочниках.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Момент последнего изменения.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Создаёт объект инфраструктуры.</summary>
    /// <param name="id">Идентификатор объекта.</param>
    /// <param name="cityId">Город.</param>
    /// <param name="assetKindCode">Код вида объекта.</param>
    /// <param name="name">Наименование.</param>
    /// <param name="updatedAt">Момент изменения.</param>
    /// <param name="parentRefId">Мягкая ссылка на объект-контейнер.</param>
    /// <param name="description">Описание.</param>
    /// <param name="lengthMeters">Протяжённость в метрах.</param>
    /// <param name="areaSqm">Площадь в квадратных метрах.</param>
    /// <param name="floors">Этажность.</param>
    /// <param name="yearBuilt">Год постройки.</param>
    /// <param name="streetId">Улица адресной привязки.</param>
    /// <param name="locationText">Текстовое описание расположения.</param>
    /// <param name="catalogVersionId">Версия каталога.</param>
    /// <param name="shape">Геометрия объекта в WGS84.</param>
    /// <returns>Новый объект.</returns>
    public static Facility Create(
        Guid id,
        Guid cityId,
        string assetKindCode,
        string name,
        DateTimeOffset updatedAt,
        Guid? parentRefId = null,
        string? description = null,
        decimal? lengthMeters = null,
        decimal? areaSqm = null,
        int? floors = null,
        int? yearBuilt = null,
        Guid? streetId = null,
        string? locationText = null,
        Guid? catalogVersionId = null,
        Geometry? shape = null)
    {
        if (lengthMeters is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lengthMeters), lengthMeters, "Протяжённость должна быть положительной.");
        }

        if (areaSqm is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(areaSqm), areaSqm, "Площадь должна быть положительной.");
        }

        if (floors is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(floors), floors, "Этажность не может быть отрицательной.");
        }

        if (yearBuilt is < 1800 or > 2200)
        {
            throw new ArgumentOutOfRangeException(nameof(yearBuilt), yearBuilt, "Год постройки вне разумного диапазона.");
        }

        return new Facility(
            Guard.NotEmpty(id, nameof(id)),
            Guard.NotEmpty(cityId, nameof(cityId)),
            Guard.NotEmpty(assetKindCode, nameof(assetKindCode), 64),
            parentRefId,
            Guard.NotEmpty(name, nameof(name), 300),
            Guard.Optional(description, nameof(description), 2000),
            lengthMeters,
            areaSqm,
            floors,
            yearBuilt,
            streetId,
            Guard.Optional(locationText, nameof(locationText), 500),
            catalogVersionId,
            GeometryGuard.Optional(
                shape,
                nameof(shape),
                typeof(Point),
                typeof(LineString),
                typeof(MultiLineString),
                typeof(Polygon),
                typeof(MultiPolygon)),
            isActive: true,
            updatedAt);
    }

    /// <summary>Выводит объект из справочников.</summary>
    /// <param name="at">Момент вывода.</param>
    public void Deactivate(DateTimeOffset at)
    {
        IsActive = false;
        UpdatedAt = at;
    }
}
