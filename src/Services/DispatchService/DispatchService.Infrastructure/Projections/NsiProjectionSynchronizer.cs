using Contracts.Nsi;
using DispatchService.Application.Projections;
using DispatchService.Infrastructure.Catalog;
using DispatchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DispatchService.Infrastructure.Projections;

/// <summary>
/// Применяет снимок справочника NSI к локальным проекциям Dispatch.
/// </summary>
/// <remarks>
/// Жизненный цикл транзакции — забота вызывающего: из консьюмера синхронизация идёт внутри
/// транзакции обработки события (Inbox + эффект), из фоновой службы — внутри своей.
/// Поэтому метод не вызывает <c>SaveChanges</c>, а только готовит изменения.
/// Удаление строк выполняется сразу (<c>ExecuteDelete</c>) и участвует в объемлющей транзакции,
/// поэтому читатели видят либо старую, либо новую версию справочника целиком.
/// </remarks>
/// <param name="dbContext">Контекст базы Dispatch.</param>
/// <param name="client">Клиент NSI.</param>
/// <param name="logger">Журнал.</param>
public sealed class NsiProjectionSynchronizer(
    DispatchDbContext dbContext,
    INsiSnapshotClient client,
    ILogger<NsiProjectionSynchronizer> logger) : INsiProjectionSynchronizer
{
    /// <inheritdoc />
    public async Task<bool> SynchronizeAsync(string scope, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);

        if (!NsiCatalogScopes.Supported.Contains(scope, StringComparer.Ordinal))
        {
            logger.LogWarning("Справочник {Scope} не поддерживается Dispatch, синхронизация пропущена.", scope);

            return false;
        }

        var remote = await client.GetVersionAsync(scope, cancellationToken);
        var applied = await dbContext.ProjectionStates
            .AsNoTracking()
            .SingleOrDefaultAsync(state => state.Scope == scope, cancellationToken);

        if (applied is not null && applied.Version >= remote.Version)
        {
            return false;
        }

        var snapshot = await client.GetSnapshotAsync(scope, remote.Version, cancellationToken);

        await ReplaceProjectionsAsync(snapshot, cancellationToken);
        await UpsertStateAsync(snapshot, cancellationToken);

        logger.LogInformation(
            "Проекция {Scope} обновлена до версии {Version} ({Rows} строк).",
            scope,
            snapshot.Version,
            snapshot.RowCount);

        return true;
    }

    /// <inheritdoc />
    public async Task SynchronizeAllAsync(CancellationToken cancellationToken)
    {
        foreach (var scope in NsiCatalogScopes.Supported)
        {
            try
            {
                await SynchronizeAsync(scope, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Один недоступный справочник не должен останавливать остальные:
                // проекции живут на предыдущей версии, повтор случится на следующем reconcile.
                logger.LogWarning(exception, "Не удалось синхронизировать справочник {Scope}.", scope);
            }
        }
    }

    private async Task ReplaceProjectionsAsync(NsiSnapshot snapshot, CancellationToken cancellationToken)
    {
        switch (snapshot.Scope)
        {
            case NsiCatalogScopes.Cities:
                DetachReplaced<CityProjection>();
                await dbContext.CityProjections.ExecuteDeleteAsync(cancellationToken);
                dbContext.CityProjections.AddRange(snapshot.Cities.Select(city => new CityProjection
                {
                    Code = city.Code,
                    Name = city.Name,
                    Timezone = city.Timezone,
                    Boundary = WkbCodec.Decode(city.BoundaryWkb),
                    IsActive = city.IsActive,
                }));
                break;

            case NsiCatalogScopes.Organizations:
                DetachReplaced<OrganizationProjection>();
                DetachReplaced<OrganizationTypeProjection>();
                await dbContext.OrganizationProjections.ExecuteDeleteAsync(cancellationToken);
                await dbContext.OrganizationTypeProjections.ExecuteDeleteAsync(cancellationToken);
                dbContext.OrganizationTypeProjections.AddRange(snapshot.OrganizationTypes.Select(type => new OrganizationTypeProjection
                {
                    Code = type.Code,
                    Name = type.Name,
                    CanOwnCoverage = type.CanOwnCoverage,
                    CanReceiveFromDispatch = type.CanReceiveFromDispatch,
                    IsActive = type.IsActive,
                }));
                dbContext.OrganizationProjections.AddRange(snapshot.Organizations.Select(organization => new OrganizationProjection
                {
                    Id = organization.Id,
                    Code = organization.Code,
                    CityCode = organization.CityCode,
                    OrganizationTypeCode = organization.OrganizationTypeCode,
                    LegalName = organization.LegalName,
                    Status = organization.Status,
                    IsIndependentCrew = organization.IsIndependentCrew,
                }));
                break;

            case NsiCatalogScopes.Categories:
                DetachReplaced<CategoryProjection>();
                await dbContext.CategoryProjections.ExecuteDeleteAsync(cancellationToken);
                dbContext.CategoryProjections.AddRange(snapshot.Categories.Select(category => new CategoryProjection
                {
                    Code = category.Code,
                    Name = category.Name,
                    ParentCode = category.ParentCode,
                    DefaultPriority = category.DefaultPriority,
                    DuplicateWindowHours = category.DuplicateWindowHours,
                    DuplicateRadiusMeters = category.DuplicateRadiusMeters,
                    IsActive = category.IsActive,
                }));
                break;

            case NsiCatalogScopes.Facilities:
                DetachReplaced<FacilityResponsibilityProjection>();
                DetachReplaced<FacilityAddressProjection>();
                DetachReplaced<FacilityProjection>();
                DetachReplaced<StreetProjection>();
                DetachReplaced<AssetKindProjection>();
                await dbContext.FacilityResponsibilityProjections.ExecuteDeleteAsync(cancellationToken);
                await dbContext.FacilityAddressProjections.ExecuteDeleteAsync(cancellationToken);
                await dbContext.FacilityProjections.ExecuteDeleteAsync(cancellationToken);
                await dbContext.StreetProjections.ExecuteDeleteAsync(cancellationToken);
                await dbContext.AssetKindProjections.ExecuteDeleteAsync(cancellationToken);

                dbContext.AssetKindProjections.AddRange(snapshot.AssetKinds.Select(kind => new AssetKindProjection
                {
                    Code = kind.Code,
                    Name = kind.Name,
                    GeometryKind = kind.GeometryKind,
                    CategoryGroup = kind.CategoryGroup,
                    HasFloors = kind.HasFloors,
                    HasLength = kind.HasLength,
                    IsActive = kind.IsActive,
                }));

                dbContext.StreetProjections.AddRange(snapshot.Streets.Select(street => new StreetProjection
                {
                    Id = street.Id,
                    CityCode = street.CityCode,
                    Name = street.Name,
                    NameFull = street.NameFull,
                    Centerline = WkbCodec.Decode(street.CenterlineWkb),
                    IsActive = street.IsActive,
                }));

                dbContext.FacilityProjections.AddRange(snapshot.Facilities.Select(facility => new FacilityProjection
                {
                    Id = facility.Id,
                    CityCode = facility.CityCode,
                    AssetKindCode = facility.AssetKindCode,
                    ParentRefId = facility.ParentRefId,
                    Name = facility.Name,
                    StreetId = facility.StreetId,
                    LocationText = facility.LocationText,
                    Latitude = facility.Latitude,
                    Longitude = facility.Longitude,
                    Shape = WkbCodec.Decode(facility.GeometryWkb)
                        ?? (facility.Latitude is { } latitude && facility.Longitude is { } longitude
                            ? new NetTopologySuite.Geometries.Point(longitude, latitude) { SRID = 4326 }
                            : null),
                    Description = facility.Description,
                    LengthMeters = facility.LengthMeters,
                    AreaSqm = facility.AreaSqm,
                    Floors = facility.Floors,
                    YearBuilt = facility.YearBuilt,
                    IsActive = facility.IsActive,
                }));

                dbContext.FacilityAddressProjections.AddRange(snapshot.Addresses.Select(address => new FacilityAddressProjection
                {
                    FacilityId = address.FacilityId,
                    Street = address.Street,
                    House = address.House,
                    Building = address.Building ?? string.Empty,
                    EntranceInfo = address.EntranceInfo,
                    PostalCode = address.PostalCode,
                    IsPrimary = address.IsPrimary,
                }));

                dbContext.FacilityResponsibilityProjections.AddRange(snapshot.Responsibilities.Select(responsibility =>
                    new FacilityResponsibilityProjection
                    {
                        FacilityId = responsibility.FacilityId,
                        CategoryCode = responsibility.CategoryCode,
                        OrganizationId = responsibility.OrganizationId,
                        Priority = responsibility.Priority,
                        ValidFrom = responsibility.ValidFrom,
                        ValidTo = responsibility.ValidTo,
                    }));
                break;

            case NsiCatalogScopes.CoverageAreas:
                DetachReplaced<CoverageAreaCategoryProjection>();
                DetachReplaced<CoverageAreaProjection>();
                await dbContext.CoverageAreaCategoryProjections.ExecuteDeleteAsync(cancellationToken);
                await dbContext.CoverageAreaProjections.ExecuteDeleteAsync(cancellationToken);

                dbContext.CoverageAreaProjections.AddRange(snapshot.CoverageAreas.Select(area => new CoverageAreaProjection
                {
                    Id = area.Id,
                    CityCode = area.CityCode,
                    OrganizationId = area.OrganizationId,
                    Name = area.Name,
                    Shape = WkbCodec.Decode(area.ShapeWkb),
                    Priority = area.Priority,
                    CoversAllCategories = area.CoversAllCategories,
                    ValidFrom = area.ValidFrom,
                    ValidTo = area.ValidTo,
                }));

                dbContext.CoverageAreaCategoryProjections.AddRange(snapshot.CoverageAreas.SelectMany(area =>
                    area.Categories.Select(categoryCode => new CoverageAreaCategoryProjection
                    {
                        CoverageAreaId = area.Id,
                        CategoryCode = categoryCode,
                    })));
                break;

            case NsiCatalogScopes.SlaRules:
                DetachReplaced<SlaRuleProjection>();
                await dbContext.SlaRuleProjections.ExecuteDeleteAsync(cancellationToken);
                dbContext.SlaRuleProjections.AddRange(snapshot.SlaRules.Select(rule => new SlaRuleProjection
                {
                    Id = rule.Id,
                    CategoryCode = rule.CategoryCode,
                    CityCode = rule.CityCode,
                    Priority = rule.Priority,
                    ReactionMinutes = rule.ReactionMinutes,
                    ResolutionMinutes = rule.ResolutionMinutes,
                    IsActive = rule.IsActive,
                }));
                break;

            case NsiCatalogScopes.Employees:
                DetachReplaced<WorkerProjection>();
                await dbContext.WorkerProjections.ExecuteDeleteAsync(cancellationToken);
                dbContext.WorkerProjections.AddRange(snapshot.Employees.Select(employee => new WorkerProjection
                {
                    Id = employee.Id,
                    OrganizationId = employee.OrganizationId,
                    DisplayName = employee.DisplayName,
                    Role = employee.Role,
                    CanBeLead = employee.CanBeLead,
                    Status = employee.Status,
                }));
                break;

            case NsiCatalogScopes.Teams:
                DetachReplaced<TeamMemberProjection>();
                DetachReplaced<TeamProjection>();
                await dbContext.TeamMemberProjections.ExecuteDeleteAsync(cancellationToken);
                await dbContext.TeamProjections.ExecuteDeleteAsync(cancellationToken);

                dbContext.TeamProjections.AddRange(snapshot.Teams.Select(team => new TeamProjection
                {
                    Id = team.Id,
                    OrganizationId = team.OrganizationId,
                    Name = team.Name,
                    Kind = team.Kind,
                    ForemanUserId = team.ForemanUserId,
                    MemberCount = team.MemberCount,
                    IsActive = team.IsActive,
                }));

                dbContext.TeamMemberProjections.AddRange(snapshot.TeamMembers.Select(member => new TeamMemberProjection
                {
                    TeamId = member.TeamId,
                    EmployeeId = member.EmployeeId,
                    RoleInTeam = member.RoleInTeam,
                    IsActive = member.IsActive,
                    JoinedAt = member.JoinedAt,
                    LeftAt = member.LeftAt,
                }));
                break;

            default:
                throw new InvalidOperationException($"Синхронизация справочника '{snapshot.Scope}' не реализована.");
        }
    }

    /// <summary>
    /// Отцепляет отслеживаемые строки проекции перед полной заменой набора.
    /// </summary>
    /// <remarks>
    /// Массовое удаление (<c>ExecuteDelete</c>) не трогает трекер: без отцепки новая строка
    /// с тем же ключом конфликтует с прежней, ещё отслеживаемой.
    /// </remarks>
    private void DetachReplaced<TEntity>()
        where TEntity : class
    {
        foreach (var entry in dbContext.ChangeTracker.Entries<TEntity>().ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private async Task UpsertStateAsync(NsiSnapshot snapshot, CancellationToken cancellationToken)
    {
        var state = await dbContext.ProjectionStates
            .SingleOrDefaultAsync(item => item.Scope == snapshot.Scope, cancellationToken);

        if (state is null)
        {
            state = new ProjectionState { Scope = snapshot.Scope };
            dbContext.ProjectionStates.Add(state);
        }

        state.Version = snapshot.Version;
        state.Checksum = snapshot.Checksum;
        state.SyncedAt = snapshot.PublishedAt;
        state.RowCount = snapshot.RowCount;
    }
}
