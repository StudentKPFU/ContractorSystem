namespace DispatchService.Infrastructure.Catalog;

/// <summary>
/// Читает версию и снимок справочника из NSI.
/// </summary>
/// <remarks>
/// Интерфейс отделяет синхронизацию проекций от транспорта: в тестах подменяется заглушкой,
/// в работе — gRPC-клиентом.
/// </remarks>
public interface INsiSnapshotClient
{
    /// <summary>Возвращает последнюю опубликованную версию справочника.</summary>
    /// <param name="scope">Имя справочника.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Параметры версии.</returns>
    Task<NsiCatalogVersion> GetVersionAsync(string scope, CancellationToken cancellationToken);

    /// <summary>Возвращает снимок опубликованной версии справочника.</summary>
    /// <param name="scope">Имя справочника.</param>
    /// <param name="version">Запрошенная версия.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Снимок справочника.</returns>
    Task<NsiSnapshot> GetSnapshotAsync(string scope, long version, CancellationToken cancellationToken);
}
