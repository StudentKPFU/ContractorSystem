namespace IncidentService.Application.Catalog;

/// <summary>
/// Локальная проекция категорий NSI: проверка категории при регистрации обращения.
/// </summary>
/// <remarks>
/// Категория приходит строкой от клиента и без проверки может быть любой: проекция
/// подтверждает, что она существует и активна. Данные обновляются синхронизацией
/// с NSI, поэтому проверка не зависит от доступности справочника в момент обращения.
/// </remarks>
public interface ICategoryCatalog
{
    /// <summary>Проверяет, что категория существует и активна.</summary>
    /// <param name="code">Код категории.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns><c>true</c>, если категорию можно использовать.</returns>
    Task<bool> IsActiveAsync(string code, CancellationToken cancellationToken);

    /// <summary>Возвращает активные категории в стабильном порядке по коду.</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Активные категории с кодами и названиями.</returns>
    Task<IReadOnlyList<CategoryOption>> GetActiveAsync(CancellationToken cancellationToken);
}
