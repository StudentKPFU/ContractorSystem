using System.Text.Json.Serialization;

namespace ContractorSystem.Web.Services;

/// <summary>Снимок справочника категорий NSI.</summary>
public sealed record CategoriesSnapshot(
    [property: JsonPropertyName("categories")] IReadOnlyList<CategoryItem>? Categories);

/// <summary>Снимок справочника объектов NSI (виды объектов и геометрии для карты).</summary>
public sealed record FacilitiesSnapshot(
    [property: JsonPropertyName("assetKinds")] IReadOnlyList<AssetKindItem>? AssetKinds,
    [property: JsonPropertyName("facilities")] IReadOnlyList<FacilityItem>? Facilities);

/// <summary>Объект инфраструктуры из снимка NSI (поля для карты).</summary>
public sealed record FacilityItem(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("assetKindCode")] string AssetKindCode,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("geometryWkb")] string? GeometryWkb,
    [property: JsonPropertyName("latitude")] double? Latitude,
    [property: JsonPropertyName("longitude")] double? Longitude,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("locationText")] string? LocationText,
    [property: JsonPropertyName("isActive")] bool IsActive);

/// <summary>Объект, передаваемый на карту Leaflet.</summary>
public sealed record FacilityMapItem(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("assetKindCode")] string AssetKindCode,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("geometryWkb")] string GeometryWkb,
    [property: JsonPropertyName("latitude")] double? Latitude,
    [property: JsonPropertyName("longitude")] double? Longitude,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("locationText")] string? LocationText);

/// <summary>Снимок справочника организаций NSI.</summary>
public sealed record OrganizationsSnapshot(
    [property: JsonPropertyName("organizations")] IReadOnlyList<OrganizationItem>? Organizations,
    [property: JsonPropertyName("organizationTypes")] IReadOnlyList<OrganizationTypeItem>? OrganizationTypes);

/// <summary>Организация из NSI.</summary>
public sealed record OrganizationItem(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("cityCode")] string CityCode,
    [property: JsonPropertyName("organizationTypeCode")] string OrganizationTypeCode,
    [property: JsonPropertyName("legalName")] string LegalName,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("isIndependentCrew")] bool IsIndependentCrew);

/// <summary>Тип организации из NSI.</summary>
public sealed record OrganizationTypeItem(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("canOwnCoverage")] bool CanOwnCoverage,
    [property: JsonPropertyName("canReceiveFromDispatch")] bool CanReceiveFromDispatch,
    [property: JsonPropertyName("isActive")] bool IsActive);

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
