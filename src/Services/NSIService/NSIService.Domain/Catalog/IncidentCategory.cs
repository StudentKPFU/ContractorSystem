namespace NSIService.Domain.Catalog;

/// <summary>
/// Категория инцидента: «Водоснабжение», «Электричество», «Дорожное покрытие».
/// </summary>
/// <remarks>
/// Категория задаёт окно и радиус поиска дубликатов (ADR-015): два обращения по одной категории
/// в пределах окна и радиуса считаются дублем. Окно подтверждения жителем (ADR-008) живёт
/// в Incident Service и от категории не зависит.
/// </remarks>
public sealed class IncidentCategory
{
    /// <summary>Окно поиска дубликатов по умолчанию — 24 часа.</summary>
    public const int DefaultDuplicateWindowHours = 24;

    /// <summary>Радиус поиска дубликатов по умолчанию — 50 метров.</summary>
    public const int DefaultDuplicateRadiusMeters = 50;

    private IncidentCategory()
    {
    }

    private IncidentCategory(
        Guid id,
        string code,
        string? parentCode,
        string name,
        IncidentPriority defaultPriority,
        int duplicateWindowHours,
        int duplicateRadiusMeters)
    {
        Id = id;
        Code = code;
        ParentCode = parentCode;
        Name = name;
        DefaultPriority = defaultPriority;
        DuplicateWindowHours = duplicateWindowHours;
        DuplicateRadiusMeters = duplicateRadiusMeters;
        IsActive = true;
    }

    /// <summary>Идентификатор категории.</summary>
    public Guid Id { get; private set; }

    /// <summary>Код категории, уникальный в пределах системы.</summary>
    public string Code { get; private set; } = string.Empty;

    /// <summary>Код родительской категории, если есть группировка.</summary>
    public string? ParentCode { get; private set; }

    /// <summary>Наименование категории.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Приоритет по умолчанию для инцидентов этой категории.</summary>
    public IncidentPriority DefaultPriority { get; private set; }

    /// <summary>Окно поиска дубликатов в часах.</summary>
    public int DuplicateWindowHours { get; private set; }

    /// <summary>Радиус поиска дубликатов в метрах.</summary>
    public int DuplicateRadiusMeters { get; private set; }

    /// <summary>Признак использования категории в справочниках.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Создаёт категорию инцидента.</summary>
    /// <param name="id">Идентификатор категории.</param>
    /// <param name="code">Код категории.</param>
    /// <param name="name">Наименование.</param>
    /// <param name="defaultPriority">Приоритет по умолчанию.</param>
    /// <param name="duplicateWindowHours">Окно поиска дубликатов в часах.</param>
    /// <param name="duplicateRadiusMeters">Радиус поиска дубликатов в метрах.</param>
    /// <param name="parentCode">Код родительской категории.</param>
    /// <returns>Новая категория.</returns>
    public static IncidentCategory Create(
        Guid id,
        string code,
        string name,
        IncidentPriority defaultPriority = IncidentPriority.Normal,
        int duplicateWindowHours = DefaultDuplicateWindowHours,
        int duplicateRadiusMeters = DefaultDuplicateRadiusMeters,
        string? parentCode = null)
        => new(
            Guard.NotEmpty(id, nameof(id)),
            Guard.NotEmpty(code, nameof(code), 64),
            Guard.Optional(parentCode, nameof(parentCode), 64),
            Guard.NotEmpty(name, nameof(name), 200),
            defaultPriority,
            Guard.Positive(duplicateWindowHours, nameof(duplicateWindowHours)),
            Guard.Positive(duplicateRadiusMeters, nameof(duplicateRadiusMeters)));

    /// <summary>Выводит категорию из справочников.</summary>
    public void Deactivate() => IsActive = false;
}
