namespace NSIService.Domain.Catalog;

/// <summary>
/// Имена справочников (scope) для версий каталога и синхронизации проекций.
/// </summary>
/// <remarks>
/// Scope — это ключ партиции события <c>CatalogVersionPublished</c> и уникальный код справочника
/// в <c>nsi_catalog_version</c>. Значения совпадают с enum <c>scope</c> в схеме события
/// <c>contracts/nsi/catalog-version-published.schema.json</c>.
/// </remarks>
public static class CatalogScopes
{
    /// <summary>Города.</summary>
    public const string Cities = "Cities";

    /// <summary>Типы и реквизиты организаций.</summary>
    public const string Organizations = "Organizations";

    /// <summary>Категории инцидентов.</summary>
    public const string Categories = "Categories";

    /// <summary>Виды объектов, улицы, объекты и ответственность за них.</summary>
    public const string Facilities = "Facilities";

    /// <summary>Сотрудники организаций.</summary>
    public const string Employees = "Employees";

    /// <summary>Бригады и их состав.</summary>
    public const string Teams = "Teams";

    /// <summary>Нормативы SLA.</summary>
    public const string SlaRules = "SLARules";

    /// <summary>Зоны обслуживания. Появятся вместе с PostGIS (N-03), сейчас не публикуются.</summary>
    public const string CoverageAreas = "CoverageAreas";

    /// <summary>Справочники, которые NSI умеет публиковать и отдавать снимком.</summary>
    public static readonly IReadOnlyList<string> Supported =
    [
        Cities,
        Organizations,
        Categories,
        Facilities,
        Employees,
        Teams,
        SlaRules,
    ];

    /// <summary>Проверяет, поддерживается ли справочник.</summary>
    /// <param name="scope">Имя справочника.</param>
    /// <returns><c>true</c>, если справочник можно публиковать и запрашивать снимком.</returns>
    public static bool IsSupported(string scope) => Supported.Contains(scope, StringComparer.Ordinal);
}
