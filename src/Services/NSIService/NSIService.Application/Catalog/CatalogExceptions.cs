namespace NSIService.Application.Catalog;

/// <summary>
/// Запрошенный справочник не поддерживается NSI.
/// </summary>
/// <param name="scope">Имя справочника.</param>
public sealed class CatalogScopeNotSupportedException(string scope)
    : Exception($"Справочник '{scope}' не поддерживается.")
{
    /// <summary>Имя справочника.</summary>
    public string Scope { get; } = scope;
}

/// <summary>
/// Справочник ещё ни разу не публиковался: снимка нет.
/// </summary>
/// <param name="scope">Имя справочника.</param>
public sealed class CatalogNotPublishedException(string scope)
    : Exception($"Справочник '{scope}' ещё не публиковался.")
{
    /// <summary>Имя справочника.</summary>
    public string Scope { get; } = scope;
}

/// <summary>
/// Снимок не соответствует опубликованной версии.
/// </summary>
/// <param name="message">Что именно не сошлось.</param>
public sealed class CatalogVersionConflictException(string message) : Exception(message);
