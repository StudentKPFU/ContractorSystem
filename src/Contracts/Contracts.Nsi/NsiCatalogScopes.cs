namespace Contracts.Nsi;

/// <summary>
/// Имена справочников NSI, которые публикуются событиями и отдаются снимком.
/// </summary>
/// <remarks>
/// Значения совпадают с <c>CatalogScopes</c> сервиса NSI и enum <c>scope</c> в схеме события
/// <c>CatalogVersionPublished</c>. Потребитель не заводит свои строки: расхождение имён
/// сломало бы и выборку снимка, и дедупликацию версий.
/// </remarks>
public static class NsiCatalogScopes
{
    /// <summary>Города.</summary>
    public const string Cities = "Cities";

    /// <summary>Зоны обслуживания организаций.</summary>
    public const string CoverageAreas = "CoverageAreas";

    /// <summary>Типы и реквизиты организаций.</summary>
    public const string Organizations = "Organizations";

    /// <summary>Категории инцидентов.</summary>
    public const string Categories = "Categories";

    /// <summary>Виды объектов, улицы, объекты, адреса и ответственность.</summary>
    public const string Facilities = "Facilities";

    /// <summary>Сотрудники.</summary>
    public const string Employees = "Employees";

    /// <summary>Бригады и состав.</summary>
    public const string Teams = "Teams";

    /// <summary>Нормативы SLA.</summary>
    public const string SlaRules = "SLARules";

    /// <summary>Справочники, которые NSI публикует в текущей версии.</summary>
    public static readonly IReadOnlyList<string> Supported =
    [
        Cities,
        CoverageAreas,
        Organizations,
        Categories,
        Facilities,
        Employees,
        Teams,
        SlaRules,
    ];
}
