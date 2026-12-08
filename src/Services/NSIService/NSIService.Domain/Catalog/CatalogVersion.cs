namespace NSIService.Domain.Catalog;

/// <summary>
/// Опубликованная версия справочника: снимок, который забирают сервисы-потребители.
/// </summary>
/// <remarks>
/// Потребители (Dispatch и другие) держат локальные проекции и обновляются по событию
/// <c>CatalogVersionPublished</c>, а не ходят в NSI на каждом запросе (ADR-003).
/// Номер версии возрастает отдельно для каждого <see cref="Scope"/>.
/// </remarks>
public sealed class CatalogVersion
{
    private CatalogVersion()
    {
    }

    private CatalogVersion(
        Guid id,
        string scope,
        long versionNumber,
        DateTimeOffset publishedAt,
        string publishedBy,
        string checksum)
    {
        Id = id;
        Scope = scope;
        VersionNumber = versionNumber;
        PublishedAt = publishedAt;
        PublishedBy = publishedBy;
        Checksum = checksum;
    }

    /// <summary>Идентификатор версии.</summary>
    public Guid Id { get; private set; }

    /// <summary>Имя справочника, см. <see cref="CatalogScopes"/>.</summary>
    public string Scope { get; private set; } = string.Empty;

    /// <summary>Номер версии в пределах справочника, возрастает от 1.</summary>
    public long VersionNumber { get; private set; }

    /// <summary>Момент публикации.</summary>
    public DateTimeOffset PublishedAt { get; private set; }

    /// <summary>Кто опубликовал версию.</summary>
    public string PublishedBy { get; private set; } = string.Empty;

    /// <summary>Контрольная сумма снимка: потребитель сверяет, что получил именно эту версию.</summary>
    public string Checksum { get; private set; } = string.Empty;

    /// <summary>Создаёт версию справочника.</summary>
    /// <param name="id">Идентификатор версии.</param>
    /// <param name="scope">Имя справочника.</param>
    /// <param name="versionNumber">Номер версии.</param>
    /// <param name="publishedAt">Момент публикации.</param>
    /// <param name="publishedBy">Кто опубликовал.</param>
    /// <param name="checksum">Контрольная сумма снимка.</param>
    /// <returns>Новая версия справочника.</returns>
    public static CatalogVersion Create(
        Guid id,
        string scope,
        long versionNumber,
        DateTimeOffset publishedAt,
        string publishedBy,
        string checksum)
    {
        if (versionNumber <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(versionNumber), versionNumber, "Номер версии начинается с 1.");
        }

        return new CatalogVersion(
            Guard.NotEmpty(id, nameof(id)),
            Guard.NotEmpty(scope, nameof(scope), 64),
            versionNumber,
            publishedAt,
            Guard.NotEmpty(publishedBy, nameof(publishedBy), 200),
            Guard.NotEmpty(checksum, nameof(checksum), 128));
    }
}
