using Microsoft.EntityFrameworkCore;
using NSIService.Domain.Assets;
using NSIService.Domain.Cities;
using NSIService.Infrastructure.Persistence;
using Xunit;

namespace Integration.Tests.Nsi;

/// <summary>
/// Проверяет модель NSI без базы: имена таблиц и частичные индексы — часть контракта схемы.
/// </summary>
/// <remarks>
/// Тест намеренно не подключается к PostgreSQL: модель строится по конфигурациям EF, а реальное
/// применение миграции проверяется запуском сервиса с <c>Database:AutoMigrate</c>.
/// </remarks>
public sealed class NsiModelTests
{
    [Fact]
    public void Model_MapsCatalogsToAgreedSnakeCaseTables()
    {
        using var context = CreateContext();

        var tables = context.Model
            .GetEntityTypes()
            .Select(entityType => entityType.GetTableName()!)
            .OrderBy(name => name)
            .ToArray();

        Assert.Equal(
            [
                "asset_kind",
                "city",
                "contractor_team_ref",
                "coverage_area",
                "coverage_area_category",
                "employee",
                "facility",
                "facility_address",
                "facility_responsibility",
                "incident_category",
                "nsi_catalog_version",
                "organization",
                "organization_type",
                "outbox",
                "sla_rule",
                "sla_rule_version",
                "street",
                "team_member",
            ],
            tables);
    }

    [Fact]
    public void Model_KeepsOnlyOneActiveResponsibilityPerFacilityAndCategory()
    {
        using var context = CreateContext();

        var index = context.Model
            .FindEntityType(typeof(FacilityResponsibility))!
            .GetIndexes()
            .Single(candidate => candidate.GetDatabaseName() == "uq_facility_responsibility_active");

        Assert.True(index.IsUnique);
        Assert.Equal("valid_to IS NULL", index.GetFilter());
    }

    [Fact]
    public void Model_KeepsOnlyOnePrimaryAddressPerFacility()
    {
        using var context = CreateContext();

        var index = context.Model
            .FindEntityType(typeof(FacilityAddress))!
            .GetIndexes()
            .Single(candidate => candidate.GetDatabaseName() == "uq_facility_address_primary");

        Assert.True(index.IsUnique);
        Assert.Equal("is_primary", index.GetFilter());
    }

    [Fact]
    public void Model_ReferencesCityByCodeFromSlaRules()
    {
        using var context = CreateContext();

        var alternateKey = context.Model
            .FindEntityType(typeof(City))!
            .GetKeys()
            .Single(key => key.GetName() == "ak_city_code");

        Assert.Equal(["Code"], alternateKey.Properties.Select(property => property.Name));
    }

    private static NsiDbContext CreateContext()
        => new(new DbContextOptionsBuilder<NsiDbContext>()
            .UseNpgsql("Host=localhost;Database=nsi_model_only", npgsql => npgsql.UseNetTopologySuite())
            .Options);
}
