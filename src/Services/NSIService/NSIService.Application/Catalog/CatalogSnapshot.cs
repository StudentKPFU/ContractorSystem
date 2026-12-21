using System.Text.Json.Serialization;

namespace NSIService.Application.Catalog;

/// <summary>
/// Снимок справочника, который забирают сервисы-потребители вместо похода в NSI на каждом запросе.
/// </summary>
/// <remarks>
/// В ответе заполнен только набор, соответствующий <see cref="Scope"/>; остальные поля не сериализуются.
/// Снимок всегда отражает **текущее** состояние справочника: исторические версии не хранятся,
/// номер версии нужен потребителю, чтобы понять, новее ли снимок того, что у него в проекции.
/// </remarks>
public sealed record CatalogSnapshot
{
    /// <summary>Имя справочника.</summary>
    [JsonPropertyName("scope")]
    public required string Scope { get; init; }

    /// <summary>Номер опубликованной версии.</summary>
    [JsonPropertyName("catalogVersion")]
    public required long CatalogVersion { get; init; }

    /// <summary>Контрольная сумма содержимого, совпадает с опубликованной версией.</summary>
    [JsonPropertyName("checksum")]
    public required string Checksum { get; init; }

    /// <summary>Момент публикации версии.</summary>
    [JsonPropertyName("publishedAt")]
    public required DateTimeOffset PublishedAt { get; init; }

    /// <summary>Города.</summary>
    [JsonPropertyName("cities")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<CityItem>? Cities { get; init; }

    /// <summary>Организации.</summary>
    [JsonPropertyName("organizations")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<OrganizationItem>? Organizations { get; init; }

    /// <summary>Типы организаций.</summary>
    [JsonPropertyName("organizationTypes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<OrganizationTypeItem>? OrganizationTypes { get; init; }

    /// <summary>Категории инцидентов.</summary>
    [JsonPropertyName("categories")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<CategoryItem>? Categories { get; init; }

    /// <summary>Виды объектов.</summary>
    [JsonPropertyName("assetKinds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<AssetKindItem>? AssetKinds { get; init; }

    /// <summary>Улицы.</summary>
    [JsonPropertyName("streets")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<StreetItem>? Streets { get; init; }

    /// <summary>Объекты инфраструктуры.</summary>
    [JsonPropertyName("facilities")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<FacilityItem>? Facilities { get; init; }

    /// <summary>Адреса объектов.</summary>
    [JsonPropertyName("addresses")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<FacilityAddressItem>? Addresses { get; init; }

    /// <summary>Ответственность организаций за объекты.</summary>
    [JsonPropertyName("responsibilities")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<FacilityResponsibilityItem>? Responsibilities { get; init; }

    /// <summary>Зоны обслуживания организаций.</summary>
    [JsonPropertyName("coverageAreas")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<CoverageAreaItem>? CoverageAreas { get; init; }

    /// <summary>Сотрудники.</summary>
    [JsonPropertyName("employees")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<EmployeeItem>? Employees { get; init; }

    /// <summary>Бригады.</summary>
    [JsonPropertyName("teams")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<TeamItem>? Teams { get; init; }

    /// <summary>Состав бригад.</summary>
    [JsonPropertyName("teamMembers")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<TeamMemberItem>? TeamMembers { get; init; }

    /// <summary>Нормативы SLA.</summary>
    [JsonPropertyName("slaRules")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SlaRuleItem>? SlaRules { get; init; }
}
