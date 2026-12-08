namespace NSIService.Domain.Catalog;

/// <summary>
/// Имена справочников (scope) для версий каталога и синхронизации проекций.
/// </summary>
/// <remarks>
/// Scope — это ключ партиции события <c>CatalogVersionPublished</c> и уникальный код справочника
/// в <c>nsi_catalog_version</c>. Список открытый: новые справочники добавляются константами.
/// </remarks>
public static class CatalogScopes
{
    /// <summary>Города.</summary>
    public const string Cities = "Cities";

    /// <summary>Типы и реквизиты организаций.</summary>
    public const string Organizations = "Organizations";

    /// <summary>Категории инцидентов.</summary>
    public const string Categories = "Categories";

    /// <summary>Виды объектов, улицы и объекты инфраструктуры.</summary>
    public const string Facilities = "Facilities";

    /// <summary>Сотрудники и бригады.</summary>
    public const string Employees = "Employees";

    /// <summary>Нормативы SLA.</summary>
    public const string Standards = "Standards";
}
