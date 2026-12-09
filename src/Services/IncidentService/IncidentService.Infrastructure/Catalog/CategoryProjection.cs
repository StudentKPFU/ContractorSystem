namespace IncidentService.Infrastructure.Catalog;

/// <summary>
/// Проекция категории инцидента из NSI.
/// </summary>
public sealed class CategoryProjection
{
    /// <summary>Код категории.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Наименование.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Признак использования.</summary>
    public bool IsActive { get; set; }
}

/// <summary>Состояние синхронизации справочника категорий.</summary>
public sealed class CategoryProjectionState
{
    /// <summary>Имя справочника.</summary>
    public string Scope { get; set; } = string.Empty;

    /// <summary>Применённая версия NSI.</summary>
    public long Version { get; set; }

    /// <summary>Контрольная сумма снимка.</summary>
    public string Checksum { get; set; } = string.Empty;

    /// <summary>Момент синхронизации.</summary>
    public DateTimeOffset SyncedAt { get; set; }
}
