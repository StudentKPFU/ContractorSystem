using NetTopologySuite.Geometries;

namespace NSIService.Domain.Assets;

/// <summary>
/// Зона обслуживания организации: полигон, в пределах которого она отвечает за категории
/// при отсутствии ответственного объекта (ADR-004).
/// </summary>
public sealed class CoverageArea
{
    private readonly List<CoverageAreaCategory> _categories = [];

    private CoverageArea()
    {
    }

    private CoverageArea(
        Guid id,
        Guid cityId,
        Guid organizationId,
        string name,
        Geometry shape,
        int priority,
        bool coversAllCategories,
        DateTimeOffset validFrom,
        DateTimeOffset? validTo,
        Guid? catalogVersionId)
    {
        Id = id;
        CityId = cityId;
        OrganizationId = organizationId;
        Name = name;
        Shape = shape;
        Priority = priority;
        CoversAllCategories = coversAllCategories;
        ValidFrom = validFrom;
        ValidTo = validTo;
        CatalogVersionId = catalogVersionId;
    }

    /// <summary>Идентификатор зоны.</summary>
    public Guid Id { get; private set; }

    /// <summary>Город.</summary>
    public Guid CityId { get; private set; }

    /// <summary>Организация, обслуживающая зону.</summary>
    public Guid OrganizationId { get; private set; }

    /// <summary>Наименование зоны.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Геометрия зоны в PostGIS (WGS84): полигон или мультиполигон.</summary>
    public Geometry Shape { get; private set; } = default!;

    /// <summary>Приоритет зоны: меньшее значение важнее при пересечении.</summary>
    public int Priority { get; private set; }

    /// <summary>Признак того, что зона покрывает все категории инцидентов.</summary>
    public bool CoversAllCategories { get; private set; }

    /// <summary>Начало действия зоны.</summary>
    public DateTimeOffset ValidFrom { get; private set; }

    /// <summary>Окончание действия; <c>null</c> — зона действует.</summary>
    public DateTimeOffset? ValidTo { get; private set; }

    /// <summary>Версия каталога, в которой зона опубликована.</summary>
    public Guid? CatalogVersionId { get; private set; }

    /// <summary>Категории, которые обслуживает зона.</summary>
    public IReadOnlyCollection<CoverageAreaCategory> Categories => _categories;

    /// <summary>Создаёт зону обслуживания.</summary>
    /// <param name="id">Идентификатор зоны.</param>
    /// <param name="cityId">Город.</param>
    /// <param name="organizationId">Организация.</param>
    /// <param name="name">Наименование.</param>
    /// <param name="shape">Геометрия зоны в WGS84.</param>
    /// <param name="validFrom">Начало действия.</param>
    /// <param name="priority">Приоритет зоны.</param>
    /// <param name="coversAllCategories">Признак покрытия всех категорий.</param>
    /// <param name="validTo">Окончание действия; необязательно.</param>
    /// <param name="catalogVersionId">Версия каталога; необязательно.</param>
    /// <returns>Новая зона обслуживания.</returns>
    public static CoverageArea Create(
        Guid id,
        Guid cityId,
        Guid organizationId,
        string name,
        Geometry shape,
        DateTimeOffset validFrom,
        int priority = 0,
        bool coversAllCategories = false,
        DateTimeOffset? validTo = null,
        Guid? catalogVersionId = null)
    {
        if (validTo is { } end && end <= validFrom)
        {
            throw new ArgumentOutOfRangeException(nameof(validTo), validTo, "Окончание действия должно быть позже начала.");
        }

        return new CoverageArea(
            Guard.NotEmpty(id, nameof(id)),
            Guard.NotEmpty(cityId, nameof(cityId)),
            Guard.NotEmpty(organizationId, nameof(organizationId)),
            Guard.NotEmpty(name, nameof(name), 300),
            GeometryGuard.Required(shape, nameof(shape), typeof(Polygon), typeof(MultiPolygon)),
            Guard.NonNegative(priority, nameof(priority)),
            coversAllCategories,
            validFrom,
            validTo,
            catalogVersionId);
    }

    /// <summary>Добавляет категорию в зону.</summary>
    /// <param name="categoryCode">Код категории инцидента.</param>
    public void AddCategory(string categoryCode)
    {
        var code = Guard.NotEmpty(categoryCode, nameof(categoryCode), 64);

        if (_categories.Any(category => category.CategoryCode == code))
        {
            throw new InvalidOperationException($"Категория '{code}' уже входит в зону {Id}.");
        }

        _categories.Add(CoverageAreaCategory.Create(Id, code));
    }
}
