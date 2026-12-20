using Microsoft.EntityFrameworkCore;
using NSIService.Application.Catalog;
using NSIService.Domain.Catalog;
using NSIService.Infrastructure.Persistence;

namespace NSIService.Infrastructure.Catalog;

/// <summary>
/// Собирает снимок справочника из базы NSI.
/// </summary>
/// <remarks>
/// Все выборки идут без отслеживания изменений и упорядочены по естественному ключу: от порядка
/// зависит контрольная сумма версии, а она сравнивается между публикацией и выдачей снимка.
/// </remarks>
/// <param name="dbContext">Контекст базы NSI.</param>
public sealed class CatalogSnapshotSource(NsiDbContext dbContext) : ICatalogSnapshotSource
{
    /// <inheritdoc />
    public async Task<CatalogSnapshotItems> BuildAsync(string scope, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);

        return scope switch
        {
            CatalogScopes.Cities => new CatalogSnapshotItems { Cities = await BuildCitiesAsync(cancellationToken) },
            CatalogScopes.Organizations => new CatalogSnapshotItems
            {
                Organizations = await BuildOrganizationsAsync(cancellationToken),
                OrganizationTypes = await BuildOrganizationTypesAsync(cancellationToken),
            },
            CatalogScopes.Categories => new CatalogSnapshotItems { Categories = await BuildCategoriesAsync(cancellationToken) },
            CatalogScopes.CoverageAreas => new CatalogSnapshotItems
            {
                CoverageAreas = await BuildCoverageAreasAsync(cancellationToken),
            },
            CatalogScopes.Facilities => await BuildFacilitiesAsync(cancellationToken),
            CatalogScopes.Employees => new CatalogSnapshotItems { Employees = await BuildEmployeesAsync(cancellationToken) },
            CatalogScopes.Teams => await BuildTeamsAsync(cancellationToken),
            CatalogScopes.SlaRules => new CatalogSnapshotItems { SlaRules = await BuildSlaRulesAsync(cancellationToken) },
            _ => throw new CatalogScopeNotSupportedException(scope),
        };
    }

    private async Task<IReadOnlyList<CityItem>> BuildCitiesAsync(CancellationToken cancellationToken)
    {
        var cities = await dbContext.Cities
            .AsNoTracking()
            .OrderBy(city => city.Code)
            .ToListAsync(cancellationToken);

        return
        [
            .. cities.Select(city => new CityItem(
                city.Code,
                city.Name,
                city.Timezone,
                city.IsActive,
                WkbCodec.Encode(city.Boundary))),
        ];
    }

    private async Task<IReadOnlyList<OrganizationItem>> BuildOrganizationsAsync(CancellationToken cancellationToken)
        => await dbContext.Organizations
            .AsNoTracking()
            .Join(
                dbContext.Cities.AsNoTracking(),
                organization => organization.CityId,
                city => city.Id,
                (organization, city) => new { organization, city.Code })
            .OrderBy(row => row.organization.Code)
            .Select(row => new OrganizationItem(
                row.organization.Id,
                row.organization.Code,
                row.Code,
                row.organization.OrganizationTypeCode,
                row.organization.LegalName,
                row.organization.Status.ToString(),
                row.organization.IsIndependentCrew))
            .ToListAsync(cancellationToken);

    private async Task<IReadOnlyList<OrganizationTypeItem>> BuildOrganizationTypesAsync(CancellationToken cancellationToken)
        => await dbContext.OrganizationTypes
            .AsNoTracking()
            .OrderBy(type => type.Code)
            .Select(type => new OrganizationTypeItem(
                type.Code,
                type.Name,
                type.CanOwnCoverage,
                type.CanReceiveFromDispatch,
                type.IsActive))
            .ToListAsync(cancellationToken);

    private async Task<IReadOnlyList<CategoryItem>> BuildCategoriesAsync(CancellationToken cancellationToken)
        => await dbContext.IncidentCategories
            .AsNoTracking()
            .OrderBy(category => category.Code)
            .Select(category => new CategoryItem(
                category.Code,
                category.Name,
                category.ParentCode,
                category.DefaultPriority.ToString(),
                category.DuplicateWindowHours,
                category.DuplicateRadiusMeters,
                category.IsActive))
            .ToListAsync(cancellationToken);

    private async Task<CatalogSnapshotItems> BuildFacilitiesAsync(CancellationToken cancellationToken)
    {
        var assetKinds = await dbContext.AssetKinds
            .AsNoTracking()
            .OrderBy(kind => kind.Code)
            .Select(kind => new AssetKindItem(
                kind.Code,
                kind.Name,
                kind.GeometryKind.ToString(),
                kind.CategoryGroup,
                kind.HasFloors,
                kind.HasLength,
                kind.IsActive))
            .ToListAsync(cancellationToken);

        var streetRows = await dbContext.Streets
            .AsNoTracking()
            .Join(
                dbContext.Cities.AsNoTracking(),
                street => street.CityId,
                city => city.Id,
                (street, city) => new { street, city.Code })
            .OrderBy(row => row.street.Name).ThenBy(row => row.street.Id)
            .ToListAsync(cancellationToken);

        var streets = streetRows
            .Select(row => new StreetItem(
                row.street.Id,
                row.Code,
                row.street.Name,
                row.street.NameFull,
                row.street.IsActive,
                WkbCodec.Encode(row.street.Centerline)))
            .ToList();

        var facilityRows = await dbContext.Facilities
            .AsNoTracking()
            .Join(
                dbContext.Cities.AsNoTracking(),
                facility => facility.CityId,
                city => city.Id,
                (facility, city) => new { facility, city.Code })
            .OrderBy(row => row.facility.Id)
            .ToListAsync(cancellationToken);

        var facilities = facilityRows
            .Select(row =>
            {
                var representative = row.facility.Shape?.PointOnSurface;
                return new FacilityItem(
                    row.facility.Id,
                    row.Code,
                    row.facility.AssetKindCode,
                    row.facility.ParentRefId,
                    row.facility.Name,
                    row.facility.StreetId,
                    row.facility.LocationText,
                    representative?.Y,
                    representative?.X,
                    row.facility.IsActive,
                    WkbCodec.Encode(row.facility.Shape),
                    row.facility.Description,
                    row.facility.LengthMeters,
                    row.facility.AreaSqm,
                    row.facility.Floors,
                    row.facility.YearBuilt);
            })
            .ToList();

        var addresses = await dbContext.FacilityAddresses
            .AsNoTracking()
            .OrderBy(address => address.FacilityId).ThenBy(address => address.House)
            .Select(address => new FacilityAddressItem(
                address.FacilityId,
                address.Street,
                address.House,
                address.Building,
                address.EntranceInfo,
                address.PostalCode,
                address.IsPrimary))
            .ToListAsync(cancellationToken);

        var responsibilities = await dbContext.FacilityResponsibilities
            .AsNoTracking()
            .OrderBy(responsibility => responsibility.FacilityId).ThenBy(responsibility => responsibility.CategoryCode)
            .Select(responsibility => new FacilityResponsibilityItem(
                responsibility.FacilityId,
                responsibility.CategoryCode,
                responsibility.OrganizationId,
                responsibility.Priority,
                responsibility.ValidFrom,
                responsibility.ValidTo))
            .ToListAsync(cancellationToken);

        return new CatalogSnapshotItems
        {
            AssetKinds = assetKinds,
            Streets = streets,
            Facilities = facilities,
            Addresses = addresses,
            Responsibilities = responsibilities,
        };
    }

    private async Task<IReadOnlyList<CoverageAreaItem>> BuildCoverageAreasAsync(CancellationToken cancellationToken)
    {
        var areaRows = await dbContext.CoverageAreas
            .AsNoTracking()
            .Join(
                dbContext.Cities.AsNoTracking(),
                area => area.CityId,
                city => city.Id,
                (area, city) => new { area, city.Code })
            .OrderBy(row => row.area.Id)
            .ToListAsync(cancellationToken);

        var categoryRows = await dbContext.CoverageAreaCategories
            .AsNoTracking()
            .OrderBy(category => category.CoverageAreaId).ThenBy(category => category.CategoryCode)
            .ToListAsync(cancellationToken);

        var categoriesByArea = categoryRows
            .GroupBy(category => category.CoverageAreaId)
            .ToDictionary(group => group.Key, group => group.Select(category => category.CategoryCode).ToArray());

        return
        [
            .. areaRows.Select(row => new CoverageAreaItem(
                row.area.Id,
                row.Code,
                row.area.OrganizationId,
                row.area.Name,
                WkbCodec.Encode(row.area.Shape),
                row.area.Priority,
                row.area.CoversAllCategories,
                categoriesByArea.TryGetValue(row.area.Id, out var categories) ? categories : [],
                row.area.ValidFrom,
                row.area.ValidTo)),
        ];
    }

    private async Task<IReadOnlyList<EmployeeItem>> BuildEmployeesAsync(CancellationToken cancellationToken)
        => await dbContext.Employees
            .AsNoTracking()
            .OrderBy(employee => employee.Id)
            .Select(employee => new EmployeeItem(
                employee.Id,
                employee.OrganizationId,
                employee.DisplayName,
                employee.Role.ToString(),
                employee.CanBeLead,
                employee.Status.ToString()))
            .ToListAsync(cancellationToken);

    private async Task<CatalogSnapshotItems> BuildTeamsAsync(CancellationToken cancellationToken)
    {
        var teams = await dbContext.ContractorTeams
            .AsNoTracking()
            .OrderBy(team => team.Id)
            .Select(team => new TeamItem(
                team.Id,
                team.OrganizationId,
                team.Name,
                team.Kind.ToString(),
                team.ForemanUserId,
                team.MemberCount,
                team.IsActive))
            .ToListAsync(cancellationToken);

        var members = await dbContext.TeamMembers
            .AsNoTracking()
            .OrderBy(member => member.TeamId).ThenBy(member => member.EmployeeId)
            .Select(member => new TeamMemberItem(
                member.TeamId,
                member.EmployeeId,
                member.RoleInTeam.ToString(),
                member.IsActive,
                member.JoinedAt,
                member.LeftAt))
            .ToListAsync(cancellationToken);

        return new CatalogSnapshotItems { Teams = teams, TeamMembers = members };
    }

    private async Task<IReadOnlyList<SlaRuleItem>> BuildSlaRulesAsync(CancellationToken cancellationToken)
        => await dbContext.SlaRules
            .AsNoTracking()
            .OrderBy(rule => rule.CityCode).ThenBy(rule => rule.CategoryCode).ThenBy(rule => rule.Priority)
            .Select(rule => new SlaRuleItem(
                rule.Id,
                rule.CategoryCode,
                rule.CityCode,
                rule.Priority.ToString(),
                rule.ReactionMinutes,
                rule.ResolutionMinutes,
                rule.IsActive))
            .ToListAsync(cancellationToken);
}
