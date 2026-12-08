namespace NSIService.Application.Catalog;

/// <summary>
/// Опубликованная версия справочника без содержимого — для bootstrap и reconcile потребителей.
/// </summary>
/// <param name="Scope">Имя справочника.</param>
/// <param name="CatalogVersion">Номер версии.</param>
/// <param name="Checksum">Контрольная сумма снимка.</param>
/// <param name="PublishedAt">Момент публикации.</param>
public sealed record CatalogVersionInfo(string Scope, long CatalogVersion, string Checksum, DateTimeOffset PublishedAt);
