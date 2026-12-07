namespace DispatchService.Application.Options;

/// <summary>
/// Настройки Dispatch Service.
/// </summary>
public sealed class DispatchOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "Dispatch";

    /// <summary>
    /// Организация-заглушка, которой назначаются все наряды.
    /// </summary>
    /// <remarks>
    /// STUB-18: маршрутизация по объекту и зоне не реализована (N-11), справочники NSI не загружены.
    /// Значение задаётся в <c>appsettings.Development.json</c>; при запуске без него сервис падает.
    /// </remarks>
    public Guid? StubContractorId { get; set; }

    /// <summary>
    /// Версия каталога, которая записывается в наряд без реальной маршрутизации.
    /// </summary>
    /// <remarks>
    /// STUB-17: проекций NSI ещё нет. Значение должно быть не меньше 1 — контракт
    /// <c>WorkOrderAssigned</c> требует <c>projectionVersion &gt;= 1</c> (S-09).
    /// </remarks>
    public long StubProjectionVersion { get; set; } = 1;
}
