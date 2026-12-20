using Contracts.Nsi.Grpc;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using NSIService.Application.Catalog;

namespace NSIService.Api.Catalog;

/// <summary>
/// Отдаёт снимок справочника партиями по gRPC.
/// </summary>
/// <remarks>
/// Партия — единица транспорта, а не транзакции: клиент накапливает все партии и применяет
/// снимок одним коммитом. Размер партии ограничен, чтобы не упереться в лимит protobuf-сообщения
/// и не держать в памяти весь справочник целиком.
/// </remarks>
/// <param name="batchSize">Сколько объектов отдавать в одной партии.</param>
public sealed class CatalogSnapshotStreamer(int batchSize)
{
    /// <summary>Отправляет снимок в поток ответа.</summary>
    /// <param name="snapshot">Снимок справочника.</param>
    /// <param name="writer">Поток ответа gRPC.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    public async Task StreamAsync(
        CatalogSnapshot snapshot,
        IServerStreamWriter<SnapshotBatch> writer,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(writer);

        var totalRows = CountRows(snapshot);
        var totalBatches = Math.Max(1, CountBatches(snapshot));
        var batchIndex = 0;

        async Task WriteAsync<TItem>(
            IReadOnlyList<TItem>? items,
            Func<IReadOnlyList<TItem>, SnapshotBatch> buildBatch)
        {
            var source = items ?? [];

            if (source.Count == 0)
            {
                batchIndex++;
                await writer.WriteAsync(
                    Decorate(buildBatch([]), totalRows, 0, batchIndex >= totalBatches),
                    cancellationToken);

                return;
            }

            for (var offset = 0; offset < source.Count; offset += batchSize)
            {
                var chunk = source.Skip(offset).Take(batchSize).ToList();

                batchIndex++;

                await writer.WriteAsync(
                    Decorate(buildBatch(chunk), totalRows, chunk.Count, batchIndex >= totalBatches),
                    cancellationToken);
            }
        }

        switch (snapshot.Scope)
        {
            case "Cities":
                await WriteAsync(snapshot.Cities, chunk => new SnapshotBatch
                {
                    Cities = new CityBatch { Items = { chunk.Select(Map) } },
                });
                break;

            case "Organizations":
                await WriteAsync(snapshot.Organizations, chunk => new SnapshotBatch
                {
                    Organizations = new OrganizationBatch { Items = { chunk.Select(Map) } },
                });
                await WriteAsync(snapshot.OrganizationTypes, chunk => new SnapshotBatch
                {
                    OrganizationTypes = new OrganizationTypeBatch { Items = { chunk.Select(Map) } },
                });
                break;

            case "Categories":
                await WriteAsync(snapshot.Categories, chunk => new SnapshotBatch
                {
                    Categories = new CategoryBatch { Items = { chunk.Select(Map) } },
                });
                break;

            case "Employees":
                await WriteAsync(snapshot.Employees, chunk => new SnapshotBatch
                {
                    Employees = new EmployeeBatch { Items = { chunk.Select(Map) } },
                });
                break;

            case "Teams":
                await WriteAsync(snapshot.Teams, chunk => new SnapshotBatch
                {
                    Teams = new TeamBatch { Items = { chunk.Select(Map) } },
                });
                await WriteAsync(snapshot.TeamMembers, chunk => new SnapshotBatch
                {
                    TeamMembers = new TeamMemberBatch { Items = { chunk.Select(Map) } },
                });
                break;

            case "SLARules":
                await WriteAsync(snapshot.SlaRules, chunk => new SnapshotBatch
                {
                    SlaRules = new SlaRuleBatch { Items = { chunk.Select(Map) } },
                });
                break;

            case "CoverageAreas":
                await WriteAsync(snapshot.CoverageAreas, chunk => new SnapshotBatch
                {
                    CoverageAreas = new CoverageAreaBatch { Items = { chunk.Select(Map) } },
                });
                break;

            case "Facilities":
                await WriteAsync(snapshot.AssetKinds, chunk => new SnapshotBatch
                {
                    AssetKinds = new AssetKindBatch { Items = { chunk.Select(Map) } },
                });
                await WriteAsync(snapshot.Streets, chunk => new SnapshotBatch
                {
                    Streets = new StreetBatch { Items = { chunk.Select(Map) } },
                });
                await WriteAsync(snapshot.Facilities, chunk => new SnapshotBatch
                {
                    Facilities = new FacilityBatch { Items = { chunk.Select(Map) } },
                });
                await WriteAsync(snapshot.Addresses, chunk => new SnapshotBatch
                {
                    Addresses = new AddressBatch { Items = { chunk.Select(Map) } },
                });
                await WriteAsync(snapshot.Responsibilities, chunk => new SnapshotBatch
                {
                    Responsibilities = new ResponsibilityBatch { Items = { chunk.Select(Map) } },
                });
                break;

            default:
                throw new InvalidOperationException($"Неизвестный справочник '{snapshot.Scope}'.");
        }

        SnapshotBatch Decorate(SnapshotBatch batch, int total, int rows, bool last)
        {
            batch.Scope = snapshot.Scope;
            batch.CatalogVersion = snapshot.CatalogVersion;
            batch.Checksum = snapshot.Checksum;
            batch.PublishedAt = Timestamp.FromDateTimeOffset(snapshot.PublishedAt);
            batch.TotalRows = total;
            batch.BatchRows = rows;
            batch.Last = last;

            return batch;
        }
    }

    private static int CountRows(CatalogSnapshot snapshot)
        => (snapshot.Cities?.Count ?? 0)
           + (snapshot.Organizations?.Count ?? 0)
           + (snapshot.OrganizationTypes?.Count ?? 0)
           + (snapshot.Categories?.Count ?? 0)
           + (snapshot.AssetKinds?.Count ?? 0)
           + (snapshot.Streets?.Count ?? 0)
           + (snapshot.Facilities?.Count ?? 0)
           + (snapshot.Addresses?.Count ?? 0)
           + (snapshot.Responsibilities?.Count ?? 0)
           + (snapshot.CoverageAreas?.Count ?? 0)
           + (snapshot.Employees?.Count ?? 0)
           + (snapshot.Teams?.Count ?? 0)
           + (snapshot.TeamMembers?.Count ?? 0)
           + (snapshot.SlaRules?.Count ?? 0);

    private int CountBatches(CatalogSnapshot snapshot)
    {
        static int Batches(int count, int size) => count == 0 ? 1 : (count + size - 1) / size;

        return Batches(snapshot.Cities?.Count ?? 0, batchSize)
               + Batches(snapshot.Organizations?.Count ?? 0, batchSize)
               + Batches(snapshot.OrganizationTypes?.Count ?? 0, batchSize)
               + Batches(snapshot.Categories?.Count ?? 0, batchSize)
               + Batches(snapshot.AssetKinds?.Count ?? 0, batchSize)
               + Batches(snapshot.Streets?.Count ?? 0, batchSize)
               + Batches(snapshot.Facilities?.Count ?? 0, batchSize)
               + Batches(snapshot.Addresses?.Count ?? 0, batchSize)
               + Batches(snapshot.Responsibilities?.Count ?? 0, batchSize)
               + Batches(snapshot.CoverageAreas?.Count ?? 0, batchSize)
               + Batches(snapshot.Employees?.Count ?? 0, batchSize)
               + Batches(snapshot.Teams?.Count ?? 0, batchSize)
               + Batches(snapshot.TeamMembers?.Count ?? 0, batchSize)
               + Batches(snapshot.SlaRules?.Count ?? 0, batchSize);
    }

    private static City Map(CityItem item) => new()
    {
        Code = item.Code,
        Name = item.Name,
        Timezone = item.Timezone,
        IsActive = item.IsActive,
        BoundaryWkb = item.BoundaryWkb ?? string.Empty,
    };

    private static Organization Map(OrganizationItem item) => new()
    {
        Id = item.Id.ToString(),
        Code = item.Code,
        CityCode = item.CityCode,
        OrganizationTypeCode = item.OrganizationTypeCode,
        LegalName = item.LegalName,
        Status = item.Status,
        IsIndependentCrew = item.IsIndependentCrew,
    };

    private static OrganizationType Map(OrganizationTypeItem item) => new()
    {
        Code = item.Code,
        Name = item.Name,
        CanOwnCoverage = item.CanOwnCoverage,
        CanReceiveFromDispatch = item.CanReceiveFromDispatch,
        IsActive = item.IsActive,
    };

    private static Category Map(CategoryItem item) => new()
    {
        Code = item.Code,
        Name = item.Name,
        ParentCode = item.ParentCode ?? string.Empty,
        DefaultPriority = item.DefaultPriority,
        DuplicateWindowHours = item.DuplicateWindowHours,
        DuplicateRadiusMeters = item.DuplicateRadiusMeters,
        IsActive = item.IsActive,
    };

    private static AssetKind Map(AssetKindItem item) => new()
    {
        Code = item.Code,
        Name = item.Name,
        GeometryKind = item.GeometryKind,
        CategoryGroup = item.CategoryGroup,
        HasFloors = item.HasFloors,
        HasLength = item.HasLength,
        IsActive = item.IsActive,
    };

    private static Street Map(StreetItem item) => new()
    {
        Id = item.Id.ToString(),
        CityCode = item.CityCode,
        Name = item.Name,
        NameFull = item.NameFull ?? string.Empty,
        IsActive = item.IsActive,
        CenterlineWkb = item.CenterlineWkb ?? string.Empty,
    };

    private static Facility Map(FacilityItem item)
    {
        var facility = new Facility
        {
            Id = item.Id.ToString(),
            CityCode = item.CityCode,
            AssetKindCode = item.AssetKindCode,
            ParentRefId = item.ParentRefId?.ToString() ?? string.Empty,
            Name = item.Name,
            StreetId = item.StreetId?.ToString() ?? string.Empty,
            LocationText = item.LocationText ?? string.Empty,
            IsActive = item.IsActive,
            ShapeWkb = item.GeometryWkb ?? string.Empty,
            Description = item.Description ?? string.Empty,
        };

        // optional-поля proto выставляются присваиванием: так взводится признак наличия.
        if (item.Latitude is { } latitude)
        {
            facility.Latitude = latitude;
        }

        if (item.Longitude is { } longitude)
        {
            facility.Longitude = longitude;
        }

        if (item.LengthMeters is { } lengthMeters)
        {
            facility.LengthMeters = (double)lengthMeters;
        }

        if (item.AreaSqm is { } areaSqm)
        {
            facility.AreaSqm = (double)areaSqm;
        }

        if (item.Floors is { } floors)
        {
            facility.Floors = floors;
        }

        if (item.YearBuilt is { } yearBuilt)
        {
            facility.YearBuilt = yearBuilt;
        }

        return facility;
    }

    private static Address Map(FacilityAddressItem item) => new()
    {
        FacilityId = item.FacilityId.ToString(),
        Street = item.Street,
        House = item.House,
        Building = item.Building ?? string.Empty,
        EntranceInfo = item.EntranceInfo ?? string.Empty,
        PostalCode = item.PostalCode ?? string.Empty,
        IsPrimary = item.IsPrimary,
    };

    private static Responsibility Map(FacilityResponsibilityItem item) => new()
    {
        FacilityId = item.FacilityId.ToString(),
        CategoryCode = item.CategoryCode,
        OrganizationId = item.OrganizationId.ToString(),
        Priority = item.Priority,
        ValidFrom = Timestamp.FromDateTimeOffset(item.ValidFrom),
        ValidTo = item.ValidTo is { } validTo ? Timestamp.FromDateTimeOffset(validTo) : null,
    };

    private static CoverageArea Map(CoverageAreaItem item) => new()
    {
        Id = item.Id.ToString(),
        CityCode = item.CityCode,
        OrganizationId = item.OrganizationId.ToString(),
        Name = item.Name,
        ShapeWkb = item.ShapeWkb ?? string.Empty,
        Priority = item.Priority,
        CoversAllCategories = item.CoversAllCategories,
        Categories = { item.Categories },
        ValidFrom = Timestamp.FromDateTimeOffset(item.ValidFrom),
        ValidTo = item.ValidTo is { } validTo ? Timestamp.FromDateTimeOffset(validTo) : null,
    };

    private static Employee Map(EmployeeItem item) => new()
    {
        Id = item.Id.ToString(),
        OrganizationId = item.OrganizationId.ToString(),
        DisplayName = item.DisplayName,
        Role = item.Role,
        CanBeLead = item.CanBeLead,
        Status = item.Status,
    };

    private static Team Map(TeamItem item) => new()
    {
        Id = item.Id.ToString(),
        OrganizationId = item.OrganizationId.ToString(),
        Name = item.Name,
        Kind = item.Kind,
        ForemanUserId = item.ForemanUserId?.ToString() ?? string.Empty,
        MemberCount = item.MemberCount,
        IsActive = item.IsActive,
    };

    private static TeamMember Map(TeamMemberItem item) => new()
    {
        TeamId = item.TeamId.ToString(),
        EmployeeId = item.EmployeeId.ToString(),
        RoleInTeam = item.RoleInTeam,
        IsActive = item.IsActive,
        JoinedAt = Timestamp.FromDateTimeOffset(item.JoinedAt),
        LeftAt = item.LeftAt is { } leftAt ? Timestamp.FromDateTimeOffset(leftAt) : null,
    };

    private static SlaRule Map(SlaRuleItem item) => new()
    {
        Id = item.Id.ToString(),
        CategoryCode = item.CategoryCode,
        CityCode = item.CityCode,
        Priority = item.Priority,
        ReactionMinutes = item.ReactionMinutes,
        ResolutionMinutes = item.ResolutionMinutes,
        IsActive = item.IsActive,
    };
}
