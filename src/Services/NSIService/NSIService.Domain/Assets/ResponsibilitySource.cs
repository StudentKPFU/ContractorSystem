namespace NSIService.Domain.Assets;

/// <summary>
/// Источник записи об ответственности организации за объект.
/// </summary>
public enum ResponsibilitySource
{
    /// <summary>Запись пришла из справочников и seed-скриптов.</summary>
    Nsi,

    /// <summary>Запись заведена администратором города вручную.</summary>
    Admin,
}
