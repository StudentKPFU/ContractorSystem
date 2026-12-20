namespace ContractorSystem.Web.Services;

/// <summary>
/// Справочники NSI для форм клиента: категории и виды объектов из снимков.
/// </summary>
/// <remarks>
/// Снимки меняются редко, поэтому кэшируются в рамках жизни приложения (scoped в WASM — по сути singleton).
/// </remarks>
/// <param name="api">Клиент API шлюза.</param>
public sealed class CatalogService(ApiClient api)
{
    private IReadOnlyList<CategoryItem>? _categories;
    private IReadOnlyList<AssetKindItem>? _assetKinds;
    private FacilitiesSnapshot? _facilitiesSnapshot;
    private IReadOnlyList<FacilityMapItem>? _mapFacilities;
    private OrganizationsSnapshot? _organizations;

    /// <summary>Возвращает активные категории инцидентов.</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Список категорий.</returns>
    /// <exception cref="ApiException">Сервис вернул ошибку (например, справочник не опубликован).</exception>
    public async Task<IReadOnlyList<CategoryItem>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        if (_categories is not null)
        {
            return _categories;
        }

        var snapshot = await api.GetAsync<CategoriesSnapshot>(
            "/api/nsi/api/v1/catalog/Categories/snapshot",
            cancellationToken);

        _categories = [.. (snapshot.Categories ?? []).Where(item => item.IsActive)];

        return _categories;
    }

    /// <summary>Возвращает активные виды объектов инфраструктуры.</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Список видов объектов.</returns>
    /// <exception cref="ApiException">Сервис вернул ошибку (например, справочник не опубликован).</exception>
    public async Task<IReadOnlyList<AssetKindItem>> GetAssetKindsAsync(CancellationToken cancellationToken = default)
    {
        if (_assetKinds is not null)
        {
            return _assetKinds;
        }

        var snapshot = await GetFacilitiesSnapshotAsync(cancellationToken);
        _assetKinds = [.. (snapshot.AssetKinds ?? []).Where(item => item.IsActive)];

        return _assetKinds;
    }

    /// <summary>Возвращает объекты инфраструктуры с геометрией для отображения на карте.</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Активные объекты с EWKB-геометрией.</returns>
    /// <exception cref="ApiException">Сервис вернул ошибку (например, справочник не опубликован).</exception>
    public async Task<IReadOnlyList<FacilityMapItem>> GetMapFacilitiesAsync(CancellationToken cancellationToken = default)
    {
        if (_mapFacilities is not null)
        {
            return _mapFacilities;
        }

        var snapshot = await GetFacilitiesSnapshotAsync(cancellationToken);
        _mapFacilities =
        [
            .. (snapshot.Facilities ?? [])
                .Where(item => item.IsActive && !string.IsNullOrWhiteSpace(item.GeometryWkb))
                .Select(item => new FacilityMapItem(
                    item.Id,
                    item.AssetKindCode,
                    item.Name,
                    item.GeometryWkb!,
                    item.Latitude,
                    item.Longitude,
                    item.Description,
                    item.LocationText)),
        ];

        return _mapFacilities;
    }

    private async Task<FacilitiesSnapshot> GetFacilitiesSnapshotAsync(CancellationToken cancellationToken)
    {
        _facilitiesSnapshot ??= await api.GetAsync<FacilitiesSnapshot>(
            "/api/nsi/api/v1/catalog/Facilities/snapshot",
            cancellationToken);

        return _facilitiesSnapshot;
    }

    /// <summary>Возвращает снимок организаций и типов организаций NSI.</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Снимок справочника организаций.</returns>
    /// <exception cref="ApiException">Сервис вернул ошибку (например, справочник не опубликован).</exception>
    public async Task<OrganizationsSnapshot> GetOrganizationsSnapshotAsync(CancellationToken cancellationToken = default)
    {
        _organizations ??= await api.GetAsync<OrganizationsSnapshot>(
            "/api/nsi/api/v1/catalog/Organizations/snapshot",
            cancellationToken);

        return _organizations;
    }
}
