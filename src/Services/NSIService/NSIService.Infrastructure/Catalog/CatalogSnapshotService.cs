using Microsoft.EntityFrameworkCore;
using NSIService.Application.Catalog;
using NSIService.Domain.Catalog;
using NSIService.Infrastructure.Persistence;

namespace NSIService.Infrastructure.Catalog;

/// <summary>
/// Выдаёт снимок опубликованной версии справочника.
/// </summary>
/// <remarks>
/// Исторические снимки не хранятся: сервис отдаёт текущее состояние справочника и проверяет,
/// что оно совпадает с опубликованной версией по контрольной сумме. Если данные менялись после
/// публикации, потребитель получает конфликт — значит, нужно опубликовать новую версию, а не
/// получить несогласованный снимок.
/// </remarks>
/// <param name="dbContext">Контекст базы NSI.</param>
/// <param name="snapshotSource">Источник содержимого справочника.</param>
public sealed class CatalogSnapshotService(
    NsiDbContext dbContext,
    ICatalogSnapshotSource snapshotSource) : ICatalogSnapshotService
{
    /// <inheritdoc />
    public async Task<CatalogVersionInfo> GetVersionAsync(string scope, CancellationToken cancellationToken)
    {
        var published = await FindPublishedVersionAsync(scope, cancellationToken);

        return new CatalogVersionInfo(scope, published.VersionNumber, published.Checksum, published.PublishedAt);
    }

    /// <inheritdoc />
    public async Task<CatalogSnapshot> GetAsync(string scope, long? version, CancellationToken cancellationToken)
    {
        if (!CatalogScopes.IsSupported(scope))
        {
            throw new CatalogScopeNotSupportedException(scope);
        }

        var published = await FindPublishedVersionAsync(scope, cancellationToken);

        if (version is { } requested && requested != published.VersionNumber)
        {
            throw new CatalogVersionConflictException(
                requested < published.VersionNumber
                    ? $"Версия {requested} устарела: опубликована версия {published.VersionNumber}."
                    : $"Версия {requested} не опубликована: последняя версия — {published.VersionNumber}.");
        }

        var items = await snapshotSource.BuildAsync(scope, cancellationToken);
        var checksum = CatalogChecksum.Compute(items);

        if (!string.Equals(checksum, published.Checksum, StringComparison.Ordinal))
        {
            throw new CatalogVersionConflictException(
                $"Данные справочника '{scope}' изменились после публикации версии {published.VersionNumber}."
                + " Опубликуйте новую версию.");
        }

        return new CatalogSnapshot
        {
            Scope = scope,
            CatalogVersion = published.VersionNumber,
            Checksum = published.Checksum,
            PublishedAt = published.PublishedAt,
            Cities = scope == CatalogScopes.Cities ? items.Cities : null,
            Organizations = scope == CatalogScopes.Organizations ? items.Organizations : null,
            OrganizationTypes = scope == CatalogScopes.Organizations ? items.OrganizationTypes : null,
            Categories = scope == CatalogScopes.Categories ? items.Categories : null,
            CoverageAreas = scope == CatalogScopes.CoverageAreas ? items.CoverageAreas : null,
            AssetKinds = scope == CatalogScopes.Facilities ? items.AssetKinds : null,
            Streets = scope == CatalogScopes.Facilities ? items.Streets : null,
            Facilities = scope == CatalogScopes.Facilities ? items.Facilities : null,
            Addresses = scope == CatalogScopes.Facilities ? items.Addresses : null,
            Responsibilities = scope == CatalogScopes.Facilities ? items.Responsibilities : null,
            Employees = scope == CatalogScopes.Employees ? items.Employees : null,
            Teams = scope == CatalogScopes.Teams ? items.Teams : null,
            TeamMembers = scope == CatalogScopes.Teams ? items.TeamMembers : null,
            SlaRules = scope == CatalogScopes.SlaRules ? items.SlaRules : null,
        };
    }

    private async Task<CatalogVersion> FindPublishedVersionAsync(string scope, CancellationToken cancellationToken)
    {
        if (!CatalogScopes.IsSupported(scope))
        {
            throw new CatalogScopeNotSupportedException(scope);
        }

        return await dbContext.CatalogVersions
            .AsNoTracking()
            .Where(catalogVersion => catalogVersion.Scope == scope)
            .OrderByDescending(catalogVersion => catalogVersion.VersionNumber)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new CatalogNotPublishedException(scope);
    }
}
