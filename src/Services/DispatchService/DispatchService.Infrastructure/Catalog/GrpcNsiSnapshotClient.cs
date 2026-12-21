using Contracts.Nsi.Grpc;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace DispatchService.Infrastructure.Catalog;

/// <summary>
/// Клиент gRPC-сервиса NSI: версия справочника и стрим снимка партиями.
/// </summary>
/// <remarks>
/// Снимок накапливается в памяти перед возвратом: синхронизатор применяет его одним коммитом,
/// поэтому частичное применение по партиям недопустимо. Партии нужны только для транспорта.
/// Проверяем, что сервер отдал столько строк, сколько объявил, и что версия в партиях не менялась.
/// Транспорт — доверенная внутренняя сеть: NSI слушает gRPC только на localhost, токен не передаётся.
/// </remarks>
/// <param name="client">Сгенерированный gRPC-клиент.</param>
/// <param name="options">Настройки связи с NSI.</param>
public sealed class GrpcNsiSnapshotClient(
    CatalogService.CatalogServiceClient client,
    IOptions<NsiOptions> options) : INsiSnapshotClient
{
    private readonly NsiOptions _options = options.Value;

    /// <inheritdoc />
    public async Task<NsiCatalogVersion> GetVersionAsync(string scope, CancellationToken cancellationToken)
    {
        var reply = await client.GetVersionAsync(
            new VersionRequest { Scope = scope },
            CreateCallOptions(cancellationToken));

        return new NsiCatalogVersion(
            reply.Scope,
            reply.CatalogVersion,
            reply.Checksum,
            reply.PublishedAt.ToDateTimeOffset());
    }

    /// <inheritdoc />
    public async Task<NsiSnapshot> GetSnapshotAsync(string scope, long version, CancellationToken cancellationToken)
    {
        using var call = client.GetSnapshot(
            new SnapshotRequest { Scope = scope, CatalogVersion = version },
            CreateCallOptions(cancellationToken));

        var cities = new List<NsiCity>();
        var organizations = new List<NsiOrganization>();
        var organizationTypes = new List<NsiOrganizationType>();
        var categories = new List<NsiCategory>();
        var assetKinds = new List<NsiAssetKind>();
        var streets = new List<NsiStreet>();
        var facilities = new List<NsiFacility>();
        var addresses = new List<NsiAddress>();
        var responsibilities = new List<NsiResponsibility>();
        var coverageAreas = new List<NsiCoverageArea>();
        var employees = new List<NsiEmployee>();
        var teams = new List<NsiTeam>();
        var teamMembers = new List<NsiTeamMember>();
        var slaRules = new List<NsiSlaRule>();

        var checksum = string.Empty;
        var catalogVersion = version;
        var publishedAt = DateTimeOffset.MinValue;
        var totalRows = 0;

        await foreach (var batch in call.ResponseStream.ReadAllAsync(cancellationToken))
        {
            checksum = batch.Checksum;
            catalogVersion = batch.CatalogVersion;
            publishedAt = batch.PublishedAt.ToDateTimeOffset();
            totalRows = batch.TotalRows;

            switch (batch.ItemsCase)
            {
                case SnapshotBatch.ItemsOneofCase.Cities:
                    cities.AddRange(batch.Cities.Items.Select(Map));
                    break;
                case SnapshotBatch.ItemsOneofCase.Organizations:
                    organizations.AddRange(batch.Organizations.Items.Select(Map));
                    break;
                case SnapshotBatch.ItemsOneofCase.OrganizationTypes:
                    organizationTypes.AddRange(batch.OrganizationTypes.Items.Select(Map));
                    break;
                case SnapshotBatch.ItemsOneofCase.Categories:
                    categories.AddRange(batch.Categories.Items.Select(Map));
                    break;
                case SnapshotBatch.ItemsOneofCase.AssetKinds:
                    assetKinds.AddRange(batch.AssetKinds.Items.Select(Map));
                    break;
                case SnapshotBatch.ItemsOneofCase.Streets:
                    streets.AddRange(batch.Streets.Items.Select(Map));
                    break;
                case SnapshotBatch.ItemsOneofCase.Facilities:
                    facilities.AddRange(batch.Facilities.Items.Select(Map));
                    break;
                case SnapshotBatch.ItemsOneofCase.Addresses:
                    addresses.AddRange(batch.Addresses.Items.Select(Map));
                    break;
                case SnapshotBatch.ItemsOneofCase.Responsibilities:
                    responsibilities.AddRange(batch.Responsibilities.Items.Select(Map));
                    break;
                case SnapshotBatch.ItemsOneofCase.CoverageAreas:
                    coverageAreas.AddRange(batch.CoverageAreas.Items.Select(Map));
                    break;
                case SnapshotBatch.ItemsOneofCase.Employees:
                    employees.AddRange(batch.Employees.Items.Select(Map));
                    break;
                case SnapshotBatch.ItemsOneofCase.Teams:
                    teams.AddRange(batch.Teams.Items.Select(Map));
                    break;
                case SnapshotBatch.ItemsOneofCase.TeamMembers:
                    teamMembers.AddRange(batch.TeamMembers.Items.Select(Map));
                    break;
                case SnapshotBatch.ItemsOneofCase.SlaRules:
                    slaRules.AddRange(batch.SlaRules.Items.Select(Map));
                    break;
                default:
                    throw new InvalidOperationException($"Партия снимка '{batch.Scope}' без данных.");
            }
        }

        var received = cities.Count + organizations.Count + organizationTypes.Count + categories.Count + assetKinds.Count
                       + streets.Count + facilities.Count + addresses.Count + responsibilities.Count
                       + coverageAreas.Count + employees.Count + teams.Count + teamMembers.Count + slaRules.Count;

        if (received != totalRows)
        {
            throw new InvalidOperationException(
                $"Снимок '{scope}' неполный: получено {received} строк из {totalRows}.");
        }

        if (catalogVersion != version)
        {
            throw new InvalidOperationException(
                $"Снимок '{scope}' пришёл с версией {catalogVersion}, запрашивали {version}.");
        }

        return new NsiSnapshot(
            scope,
            catalogVersion,
            checksum,
            publishedAt,
            cities,
            organizations,
            categories,
            assetKinds,
            streets,
            facilities,
            addresses,
            responsibilities,
            employees,
            teams,
            teamMembers,
            slaRules)
        {
            OrganizationTypes = organizationTypes,
            CoverageAreas = coverageAreas,
        };
    }

    private CallOptions CreateCallOptions(CancellationToken cancellationToken)
        => new CallOptions(deadline: DateTime.UtcNow.Add(_options.RequestTimeout))
            .WithCancellationToken(cancellationToken);

    private static NsiCity Map(City item) => new(
        item.Code,
        item.Name,
        item.Timezone,
        item.IsActive,
        NullIfEmpty(item.BoundaryWkb));

    private static NsiOrganization Map(Organization item) => new(
        ParseGuid(item.Id),
        item.Code,
        item.CityCode,
        item.OrganizationTypeCode,
        item.LegalName,
        item.Status,
        item.IsIndependentCrew);

    private static NsiOrganizationType Map(OrganizationType item) => new(
        item.Code,
        item.Name,
        item.CanOwnCoverage,
        item.CanReceiveFromDispatch,
        item.IsActive);

    private static NsiCategory Map(Category item) => new(
        item.Code,
        item.Name,
        string.IsNullOrEmpty(item.ParentCode) ? null : item.ParentCode,
        item.DefaultPriority,
        item.DuplicateWindowHours,
        item.DuplicateRadiusMeters,
        item.IsActive);

    private static NsiAssetKind Map(AssetKind item) => new(
        item.Code,
        item.Name,
        item.GeometryKind,
        item.CategoryGroup,
        item.HasFloors,
        item.HasLength,
        item.IsActive);

    private static NsiStreet Map(Street item) => new(
        ParseGuid(item.Id),
        item.CityCode,
        item.Name,
        string.IsNullOrEmpty(item.NameFull) ? null : item.NameFull,
        item.IsActive,
        NullIfEmpty(item.CenterlineWkb));

    private static NsiFacility Map(Facility item) => new(
        ParseGuid(item.Id),
        item.CityCode,
        item.AssetKindCode,
        ParseOptionalGuid(item.ParentRefId),
        item.Name,
        ParseOptionalGuid(item.StreetId),
        string.IsNullOrEmpty(item.LocationText) ? null : item.LocationText,
        item.HasLatitude ? item.Latitude : null,
        item.HasLongitude ? item.Longitude : null,
        item.IsActive,
        NullIfEmpty(item.ShapeWkb),
        string.IsNullOrEmpty(item.Description) ? null : item.Description,
        item.HasLengthMeters ? (decimal)item.LengthMeters : null,
        item.HasAreaSqm ? (decimal)item.AreaSqm : null,
        item.HasFloors ? item.Floors : null,
        item.HasYearBuilt ? item.YearBuilt : null);

    private static NsiAddress Map(Address item) => new(
        ParseGuid(item.FacilityId),
        item.Street,
        item.House,
        string.IsNullOrEmpty(item.Building) ? null : item.Building,
        string.IsNullOrEmpty(item.EntranceInfo) ? null : item.EntranceInfo,
        string.IsNullOrEmpty(item.PostalCode) ? null : item.PostalCode,
        item.IsPrimary);

    private static NsiResponsibility Map(Responsibility item) => new(
        ParseGuid(item.FacilityId),
        item.CategoryCode,
        ParseGuid(item.OrganizationId),
        item.Priority,
        item.ValidFrom.ToDateTimeOffset(),
        item.ValidTo?.ToDateTimeOffset());

    private static NsiCoverageArea Map(CoverageArea item) => new(
        ParseGuid(item.Id),
        item.CityCode,
        ParseGuid(item.OrganizationId),
        item.Name,
        NullIfEmpty(item.ShapeWkb),
        item.Priority,
        item.CoversAllCategories,
        [.. item.Categories],
        item.ValidFrom.ToDateTimeOffset(),
        item.ValidTo?.ToDateTimeOffset());

    private static NsiEmployee Map(Employee item) => new(
        ParseGuid(item.Id),
        ParseGuid(item.OrganizationId),
        item.DisplayName,
        item.Role,
        item.CanBeLead,
        item.Status);

    private static NsiTeam Map(Team item) => new(
        ParseGuid(item.Id),
        ParseGuid(item.OrganizationId),
        item.Name,
        item.Kind,
        ParseOptionalGuid(item.ForemanUserId),
        item.MemberCount,
        item.IsActive);

    private static NsiTeamMember Map(TeamMember item) => new(
        ParseGuid(item.TeamId),
        ParseGuid(item.EmployeeId),
        item.RoleInTeam,
        item.IsActive,
        item.JoinedAt.ToDateTimeOffset(),
        item.LeftAt?.ToDateTimeOffset());

    private static NsiSlaRule Map(SlaRule item) => new(
        ParseGuid(item.Id),
        item.CategoryCode,
        item.CityCode,
        item.Priority,
        item.ReactionMinutes,
        item.ResolutionMinutes,
        item.IsActive);

    private static Guid ParseGuid(string value)
        => Guid.TryParse(value, out var parsed)
            ? parsed
            : throw new InvalidOperationException($"NSI вернула некорректный идентификатор '{value}'.");

    private static Guid? ParseOptionalGuid(string value)
        => string.IsNullOrEmpty(value) ? null : ParseGuid(value);

    private static string? NullIfEmpty(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value;
}
