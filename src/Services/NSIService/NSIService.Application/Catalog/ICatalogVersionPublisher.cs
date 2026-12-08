namespace NSIService.Application.Catalog;

/// <summary>
/// Публикует новую версию справочника и ставит событие <c>CatalogVersionPublished</c> в Outbox.
/// </summary>
public interface ICatalogVersionPublisher
{
    /// <summary>Публикует новую версию справочника.</summary>
    /// <param name="scope">Имя справочника, см. <c>CatalogScopes</c>.</param>
    /// <param name="actor">Кто публикует.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Параметры опубликованной версии.</returns>
    /// <exception cref="CatalogScopeNotSupportedException">Справочник не поддерживается.</exception>
    /// <exception cref="CatalogVersionConflictException">Версию одновременно опубликовал другой запрос.</exception>
    Task<CatalogVersionPublishedResult> PublishAsync(
        string scope,
        CatalogActor actor,
        CancellationToken cancellationToken);
}

/// <summary>Результат публикации версии справочника.</summary>
/// <param name="Scope">Имя справочника.</param>
/// <param name="CatalogVersion">Номер опубликованной версии.</param>
/// <param name="Checksum">Контрольная сумма снимка.</param>
/// <param name="PublishedAt">Момент публикации.</param>
/// <param name="ItemCount">Сколько сущностей попало в снимок.</param>
public sealed record CatalogVersionPublishedResult(
    string Scope,
    long CatalogVersion,
    string Checksum,
    DateTimeOffset PublishedAt,
    int ItemCount);
