using Contracts.Messaging;
using Contracts.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;
using NSIService.Domain.Assets;
using NSIService.Domain.Catalog;
using NSIService.Domain.Cities;
using NSIService.Domain.Employees;
using NSIService.Domain.Organizations;
using NSIService.Domain.Sla;
using NSIService.Infrastructure.Persistence.Configurations;

namespace NSIService.Infrastructure.Persistence;

/// <summary>
/// Контекст базы NSI Service: справочники, объекты, сотрудники и нормативы.
/// </summary>
/// <remarks>
/// Схема повторяет <c>docs/diagrams/database/nsi-service.mmd</c>. Геометрии хранятся в PostGIS:
/// границы города, осевые линии улиц, формы объектов и полигоны зон (ADR-028, N-03).
/// </remarks>
/// <param name="options">Параметры контекста.</param>
public sealed class NsiDbContext(DbContextOptions<NsiDbContext> options) : DbContext(options)
{
    /// <summary>Города.</summary>
    public DbSet<City> Cities => Set<City>();

    /// <summary>Типы организаций.</summary>
    public DbSet<OrganizationType> OrganizationTypes => Set<OrganizationType>();

    /// <summary>Организации-подрядчики.</summary>
    public DbSet<Organization> Organizations => Set<Organization>();

    /// <summary>Категории инцидентов.</summary>
    public DbSet<IncidentCategory> IncidentCategories => Set<IncidentCategory>();

    /// <summary>Версии справочников.</summary>
    public DbSet<CatalogVersion> CatalogVersions => Set<CatalogVersion>();

    /// <summary>Виды объектов инфраструктуры.</summary>
    public DbSet<AssetKind> AssetKinds => Set<AssetKind>();

    /// <summary>Улицы.</summary>
    public DbSet<Street> Streets => Set<Street>();

    /// <summary>Объекты инфраструктуры.</summary>
    public DbSet<Facility> Facilities => Set<Facility>();

    /// <summary>Адреса объектов.</summary>
    public DbSet<FacilityAddress> FacilityAddresses => Set<FacilityAddress>();

    /// <summary>Ответственность организаций за объекты.</summary>
    public DbSet<FacilityResponsibility> FacilityResponsibilities => Set<FacilityResponsibility>();

    /// <summary>Зоны обслуживания организаций.</summary>
    public DbSet<CoverageArea> CoverageAreas => Set<CoverageArea>();

    /// <summary>Категории зон обслуживания.</summary>
    public DbSet<CoverageAreaCategory> CoverageAreaCategories => Set<CoverageAreaCategory>();

    /// <summary>Сотрудники организаций.</summary>
    public DbSet<Employee> Employees => Set<Employee>();

    /// <summary>Бригады организаций.</summary>
    public DbSet<ContractorTeam> ContractorTeams => Set<ContractorTeam>();

    /// <summary>Состав бригад.</summary>
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();

    /// <summary>Нормативы SLA.</summary>
    public DbSet<SlaRule> SlaRules => Set<SlaRule>();

    /// <summary>История версий нормативов SLA.</summary>
    public DbSet<SlaRuleVersion> SlaRuleVersions => Set<SlaRuleVersion>();

    /// <summary>События, ожидающие публикации в Kafka.</summary>
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfiguration(new CityConfiguration());
        modelBuilder.ApplyConfiguration(new OrganizationTypeConfiguration());
        modelBuilder.ApplyConfiguration(new OrganizationConfiguration());
        modelBuilder.ApplyConfiguration(new IncidentCategoryConfiguration());
        modelBuilder.ApplyConfiguration(new CatalogVersionConfiguration());
        modelBuilder.ApplyConfiguration(new AssetKindConfiguration());
        modelBuilder.ApplyConfiguration(new StreetConfiguration());
        modelBuilder.ApplyConfiguration(new FacilityConfiguration());
        modelBuilder.ApplyConfiguration(new FacilityAddressConfiguration());
        modelBuilder.ApplyConfiguration(new FacilityResponsibilityConfiguration());
        modelBuilder.ApplyConfiguration(new CoverageAreaConfiguration());
        modelBuilder.ApplyConfiguration(new CoverageAreaCategoryConfiguration());
        modelBuilder.ApplyConfiguration(new EmployeeConfiguration());
        modelBuilder.ApplyConfiguration(new ContractorTeamConfiguration());
        modelBuilder.ApplyConfiguration(new TeamMemberConfiguration());
        modelBuilder.ApplyConfiguration(new SlaRuleConfiguration());
        modelBuilder.ApplyConfiguration(new SlaRuleVersionConfiguration());

        modelBuilder.ApplyOutboxConfiguration();

        base.OnModelCreating(modelBuilder);
    }
}
