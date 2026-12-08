using System.Text.Json.Serialization;

namespace Contracts.Events.Catalog;

/// <summary>
/// Тело события <c>CatalogVersionPublished</c> v1: опубликована новая версия справочника.
/// </summary>
/// <remarks>
/// Событие только сигналит об изменении: снимок справочника потребитель забирает по API NSI
/// (ADR-003). Ключ партиции — <c>scope</c>, поэтому все версии одного справочника идут по порядку.
/// Схема — <c>contracts/nsi/catalog-version-published.schema.json</c>.
/// </remarks>
public sealed record CatalogVersionPublishedV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.CatalogVersionPublished;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Имя справочника: <c>Cities</c>, <c>Facilities</c>, <c>SLARules</c> и другие.</summary>
    [JsonPropertyName("scope")]
    public required string Scope { get; init; }

    /// <summary>Номер опубликованной версии, возрастает от 1 в пределах справочника.</summary>
    [JsonPropertyName("catalogVersion")]
    public required long CatalogVersion { get; init; }

    /// <summary>Контрольная сумма снимка: потребитель сверяет, что получил именно эту версию.</summary>
    [JsonPropertyName("checksum")]
    public required string Checksum { get; init; }

    /// <summary>Кто опубликовал версию.</summary>
    [JsonPropertyName("publishedBy")]
    public required Guid PublishedBy { get; init; }

    /// <summary>Момент публикации.</summary>
    [JsonPropertyName("publishedAt")]
    public required DateTimeOffset PublishedAt { get; init; }
}
