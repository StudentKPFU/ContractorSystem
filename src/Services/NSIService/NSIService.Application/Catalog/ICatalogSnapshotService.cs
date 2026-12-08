namespace NSIService.Application.Catalog;

/// <summary>
/// Отдаёт снимок опубликованной версии справочника.
/// </summary>
public interface ICatalogSnapshotService
{
    /// <summary>Возвращает снимок справочника.</summary>
    /// <param name="scope">Имя справочника, см. <c>CatalogScopes</c>.</param>
    /// <param name="version">Запрошенная версия; <c>null</c> — последняя опубликованная.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Снимок справочника.</returns>
    /// <exception cref="CatalogScopeNotSupportedException">Справочник не поддерживается.</exception>
    /// <exception cref="CatalogNotPublishedException">Справочник ещё не публиковался.</exception>
    /// <exception cref="CatalogVersionConflictException">
    /// Запрошена не последняя версия или данные изменились после публикации.
    /// </exception>
    Task<CatalogSnapshot> GetAsync(string scope, long? version, CancellationToken cancellationToken);

    /// <summary>Возвращает параметры последней опубликованной версии, не выгружая данные.</summary>
    /// <param name="scope">Имя справочника.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Параметры версии.</returns>
    /// <exception cref="CatalogScopeNotSupportedException">Справочник не поддерживается.</exception>
    /// <exception cref="CatalogNotPublishedException">Справочник ещё не публиковался.</exception>
    Task<CatalogVersionInfo> GetVersionAsync(string scope, CancellationToken cancellationToken);
}
