namespace NSIService.Application.Catalog;

/// <summary>
/// Кто публикует версию справочника.
/// </summary>
/// <param name="Id">Идентификатор из токена: попадает в событие как <c>publishedBy</c>.</param>
/// <param name="Name">Отображаемое имя для журнала в базе.</param>
/// <param name="Role">Роль из токена: попадает в конверт события.</param>
public sealed record CatalogActor(Guid Id, string? Name, string? Role);
