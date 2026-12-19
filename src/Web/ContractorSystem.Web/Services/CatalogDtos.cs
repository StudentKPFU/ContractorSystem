using System.Text.Json.Serialization;

namespace ContractorSystem.Web.Services;

/// <summary>Снимок справочника категорий NSI.</summary>
public sealed record CategoriesSnapshot(
    [property: JsonPropertyName("categories")] IReadOnlyList<CategoryItem>? Categories);

/// <summary>Снимок справочника объектов NSI (для UI нужны виды объектов).</summary>
public sealed record FacilitiesSnapshot(
    [property: JsonPropertyName("assetKinds")] IReadOnlyList<AssetKindItem>? AssetKinds);

/// <summary>Категория инцидента из NSI.</summary>
public sealed record CategoryItem(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("isActive")] bool IsActive);

/// <summary>Вид объекта инфраструктуры из NSI.</summary>
public sealed record AssetKindItem(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("isActive")] bool IsActive);
