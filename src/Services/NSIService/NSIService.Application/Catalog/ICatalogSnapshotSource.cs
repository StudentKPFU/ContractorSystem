namespace NSIService.Application.Catalog;

/// <summary>
/// Собирает содержимое справочника из базы NSI.
/// </summary>
/// <remarks>
/// Реализация читает данные без отслеживания изменений и в стабильном порядке: от порядка зависит
/// контрольная сумма снимка, по которой потребитель сверяет версию.
/// </remarks>
public interface ICatalogSnapshotSource
{
    /// <summary>Собирает набор сущностей справочника.</summary>
    /// <param name="scope">Имя справочника, см. <c>CatalogScopes</c>.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Набор сущностей справочника.</returns>
    /// <exception cref="CatalogScopeNotSupportedException">Справочник не поддерживается.</exception>
    Task<CatalogSnapshotItems> BuildAsync(string scope, CancellationToken cancellationToken);
}
