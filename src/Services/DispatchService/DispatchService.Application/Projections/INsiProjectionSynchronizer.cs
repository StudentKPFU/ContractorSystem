namespace DispatchService.Application.Projections;

/// <summary>
/// Синхронизирует локальные проекции справочников с NSI.
/// </summary>
/// <remarks>
/// Один и тот же путь используется тремя входами: bootstrap при старте, событие
/// <c>CatalogVersionPublished</c> и периодический reconcile. Синхронизация идемпотентна:
/// если применённая версия не старше удалённой, работа не выполняется.
/// </remarks>
public interface INsiProjectionSynchronizer
{
    /// <summary>Синхронизирует один справочник.</summary>
    /// <param name="scope">Имя справочника, см. <c>NsiCatalogScopes</c>.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns><c>true</c>, если проекции были обновлены.</returns>
    Task<bool> SynchronizeAsync(string scope, CancellationToken cancellationToken);

    /// <summary>Синхронизирует все поддерживаемые справочники (bootstrap и reconcile).</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    Task SynchronizeAllAsync(CancellationToken cancellationToken);
}
