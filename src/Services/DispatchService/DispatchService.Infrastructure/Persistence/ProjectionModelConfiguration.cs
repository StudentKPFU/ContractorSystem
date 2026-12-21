using DispatchService.Infrastructure.Projections;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Infrastructure.Persistence;

/// <summary>
/// Конфигурация таблиц проекций NSI в базе Dispatch.
/// </summary>
/// <remarks>
/// Таблица на справочник, как в ADR-003: маршрутизация обращается к конкретной проекции,
/// а не разбирает общий jsonb. Имена таблиц и колонок — <c>snake_case</c>.
/// Глобальных внешних ключей между проекциями нет: справочники синхронизируются независимо,
/// и порядок применения версий не должен ломать загрузку.
/// </remarks>
internal static class ProjectionModelConfiguration
{
    /// <summary>Добавляет проекции NSI в модель контекста.</summary>
    /// <param name="modelBuilder">Построитель модели EF Core.</param>
    /// <returns>Тот же построитель для цепочки вызовов.</returns>
    public static ModelBuilder ApplyNsiProjections(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<ProjectionState>(entity =>
        {
            entity.ToTable("projection_state");
            entity.HasKey(state => state.Scope);
            entity.Property(state => state.Scope).HasColumnName("scope").HasMaxLength(64);
            entity.Property(state => state.Version).HasColumnName("version").IsRequired();
            entity.Property(state => state.Checksum).HasColumnName("checksum").HasMaxLength(128).IsRequired();
            entity.Property(state => state.SyncedAt).HasColumnName("synced_at").IsRequired();
            entity.Property(state => state.RowCount).HasColumnName("row_count").IsRequired();
        });

        modelBuilder.Entity<CityProjection>(entity =>
        {
            entity.ToTable("city_projection");
            entity.HasKey(city => city.Code);
            entity.Property(city => city.Code).HasColumnName("code").HasMaxLength(32);
            entity.Property(city => city.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            entity.Property(city => city.Timezone).HasColumnName("timezone").HasMaxLength(64).IsRequired();
            entity.Property(city => city.Boundary).HasColumnName("boundary").HasColumnType("geometry (geometry)");
            entity.Property(city => city.IsActive).HasColumnName("is_active").IsRequired();
            entity.HasIndex(city => city.Boundary).HasDatabaseName("ix_city_projection_boundary").HasMethod("gist");
        });

        modelBuilder.Entity<OrganizationProjection>(entity =>
        {
            entity.ToTable("organization_projection");
            entity.HasKey(organization => organization.Id);
            entity.Property(organization => organization.Id).HasColumnName("id");
            entity.Property(organization => organization.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
            entity.Property(organization => organization.CityCode).HasColumnName("city_code").HasMaxLength(32).IsRequired();
            entity.Property(organization => organization.OrganizationTypeCode)
                .HasColumnName("organization_type_code").HasMaxLength(64).IsRequired();
            entity.Property(organization => organization.LegalName).HasColumnName("legal_name").HasMaxLength(300).IsRequired();
            entity.Property(organization => organization.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
            entity.Property(organization => organization.IsIndependentCrew)
                .HasColumnName("is_independent_crew").IsRequired();
        });

        modelBuilder.Entity<CategoryProjection>(entity =>
        {
            entity.ToTable("category_projection");
            entity.HasKey(category => category.Code);
            entity.Property(category => category.Code).HasColumnName("code").HasMaxLength(64);
            entity.Property(category => category.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            entity.Property(category => category.ParentCode).HasColumnName("parent_code").HasMaxLength(64);
            entity.Property(category => category.DefaultPriority)
                .HasColumnName("default_priority").HasMaxLength(32).IsRequired();
            entity.Property(category => category.DuplicateWindowHours)
                .HasColumnName("duplicate_window_hours").IsRequired();
            entity.Property(category => category.DuplicateRadiusMeters)
                .HasColumnName("duplicate_radius_meters").IsRequired();
            entity.Property(category => category.IsActive).HasColumnName("is_active").IsRequired();
        });

        modelBuilder.Entity<AssetKindProjection>(entity =>
        {
            entity.ToTable("asset_kind_projection");
            entity.HasKey(kind => kind.Code);
            entity.Property(kind => kind.Code).HasColumnName("code").HasMaxLength(64);
            entity.Property(kind => kind.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            entity.Property(kind => kind.GeometryKind).HasColumnName("geometry_kind").HasMaxLength(32).IsRequired();
            entity.Property(kind => kind.CategoryGroup).HasColumnName("category_group").HasMaxLength(64).IsRequired();
            entity.Property(kind => kind.HasFloors).HasColumnName("has_floors").IsRequired();
            entity.Property(kind => kind.HasLength).HasColumnName("has_length").IsRequired();
            entity.Property(kind => kind.IsActive).HasColumnName("is_active").IsRequired();
        });

        modelBuilder.Entity<StreetProjection>(entity =>
        {
            entity.ToTable("street_projection");
            entity.HasKey(street => street.Id);
            entity.Property(street => street.Id).HasColumnName("id");
            entity.Property(street => street.CityCode).HasColumnName("city_code").HasMaxLength(32).IsRequired();
            entity.Property(street => street.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            entity.Property(street => street.NameFull).HasColumnName("name_full").HasMaxLength(300);
            entity.Property(street => street.Centerline).HasColumnName("centerline").HasColumnType("geometry (geometry)");
            entity.Property(street => street.IsActive).HasColumnName("is_active").IsRequired();
            entity.HasIndex(street => street.Centerline).HasDatabaseName("ix_street_projection_centerline").HasMethod("gist");
        });

        modelBuilder.Entity<OrganizationTypeProjection>(entity =>
        {
            entity.ToTable("organization_type_projection");
            entity.HasKey(type => type.Code);
            entity.Property(type => type.Code).HasColumnName("code").HasMaxLength(64);
            entity.Property(type => type.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            entity.Property(type => type.CanOwnCoverage).HasColumnName("can_own_coverage").IsRequired();
            entity.Property(type => type.CanReceiveFromDispatch).HasColumnName("can_receive_from_dispatch").IsRequired();
            entity.Property(type => type.IsActive).HasColumnName("is_active").IsRequired();
        });

        modelBuilder.Entity<FacilityProjection>(entity =>
        {
            entity.ToTable("facility_projection");
            entity.HasKey(facility => facility.Id);
            entity.Property(facility => facility.Id).HasColumnName("id");
            entity.Property(facility => facility.CityCode).HasColumnName("city_code").HasMaxLength(32).IsRequired();
            entity.Property(facility => facility.AssetKindCode).HasColumnName("asset_kind_code").HasMaxLength(64).IsRequired();
            entity.Property(facility => facility.ParentRefId).HasColumnName("parent_ref_id");
            entity.Property(facility => facility.Name).HasColumnName("name").HasMaxLength(300).IsRequired();
            entity.Property(facility => facility.StreetId).HasColumnName("street_id");
            entity.Property(facility => facility.LocationText).HasColumnName("location_text").HasMaxLength(500);
            entity.Property(facility => facility.Latitude).HasColumnName("latitude");
            entity.Property(facility => facility.Longitude).HasColumnName("longitude");
            entity.Property(facility => facility.Shape).HasColumnName("shape").HasColumnType("geometry (geometry)");
            entity.Property(facility => facility.Description).HasColumnName("description").HasMaxLength(2000);
            entity.Property(facility => facility.LengthMeters).HasColumnName("length_meters").HasPrecision(12, 2);
            entity.Property(facility => facility.AreaSqm).HasColumnName("area_sqm").HasPrecision(14, 2);
            entity.Property(facility => facility.Floors).HasColumnName("floors");
            entity.Property(facility => facility.YearBuilt).HasColumnName("year_built");
            entity.Property(facility => facility.IsActive).HasColumnName("is_active").IsRequired();

            entity.HasIndex(facility => new { facility.CityCode, facility.IsActive })
                .HasDatabaseName("ix_facility_projection_city_active");
            entity.HasIndex(facility => facility.StreetId).HasDatabaseName("ix_facility_projection_street");
            entity.HasIndex(facility => facility.Shape).HasDatabaseName("ix_facility_projection_shape").HasMethod("gist");
        });

        modelBuilder.Entity<FacilityAddressProjection>(entity =>
        {
            entity.ToTable("facility_address_projection");
            entity.HasKey(address => new { address.FacilityId, address.Street, address.House, address.Building });
            entity.Property(address => address.FacilityId).HasColumnName("facility_id");
            entity.Property(address => address.Street).HasColumnName("street").HasMaxLength(200);
            entity.Property(address => address.House).HasColumnName("house").HasMaxLength(32);
            entity.Property(address => address.Building).HasColumnName("building").HasMaxLength(32).IsRequired();
            entity.Property(address => address.EntranceInfo).HasColumnName("entrance_info").HasMaxLength(200);
            entity.Property(address => address.PostalCode).HasColumnName("postal_code").HasMaxLength(16);
            entity.Property(address => address.IsPrimary).HasColumnName("is_primary").IsRequired();

            entity.HasIndex(address => address.FacilityId).HasDatabaseName("ix_facility_address_projection_facility");
        });

        modelBuilder.Entity<FacilityResponsibilityProjection>(entity =>
        {
            entity.ToTable("facility_responsibility_projection");
            entity.HasKey(responsibility => new
            {
                responsibility.FacilityId,
                responsibility.CategoryCode,
                responsibility.ValidFrom,
            });

            entity.Property(responsibility => responsibility.FacilityId).HasColumnName("facility_id");
            entity.Property(responsibility => responsibility.CategoryCode).HasColumnName("category_code").HasMaxLength(64);
            entity.Property(responsibility => responsibility.ValidFrom).HasColumnName("valid_from");
            entity.Property(responsibility => responsibility.OrganizationId).HasColumnName("organization_id").IsRequired();
            entity.Property(responsibility => responsibility.Priority).HasColumnName("priority").IsRequired();
            entity.Property(responsibility => responsibility.ValidTo).HasColumnName("valid_to");

            entity.HasIndex(responsibility => responsibility.OrganizationId)
                .HasDatabaseName("ix_facility_responsibility_projection_organization");
            entity.HasIndex(responsibility => new { responsibility.FacilityId, responsibility.CategoryCode })
                .HasDatabaseName("ix_facility_responsibility_projection_lookup");
        });

        modelBuilder.Entity<CoverageAreaProjection>(entity =>
        {
            entity.ToTable("coverage_area_projection");
            entity.HasKey(area => area.Id);
            entity.Property(area => area.Id).HasColumnName("id");
            entity.Property(area => area.CityCode).HasColumnName("city_code").HasMaxLength(32).IsRequired();
            entity.Property(area => area.OrganizationId).HasColumnName("organization_id").IsRequired();
            entity.Property(area => area.Name).HasColumnName("name").HasMaxLength(300).IsRequired();
            entity.Property(area => area.Shape).HasColumnName("shape").HasColumnType("geometry (geometry)");
            entity.Property(area => area.Priority).HasColumnName("priority").IsRequired();
            entity.Property(area => area.CoversAllCategories).HasColumnName("covers_all_categories").IsRequired();
            entity.Property(area => area.ValidFrom).HasColumnName("valid_from").IsRequired();
            entity.Property(area => area.ValidTo).HasColumnName("valid_to");

            entity.HasIndex(area => area.Shape).HasDatabaseName("ix_coverage_area_projection_shape").HasMethod("gist");
            entity.HasIndex(area => area.OrganizationId).HasDatabaseName("ix_coverage_area_projection_organization");
            entity.HasIndex(area => new { area.CityCode, area.ValidFrom, area.ValidTo })
                .HasDatabaseName("ix_coverage_area_projection_validity");
        });

        modelBuilder.Entity<CoverageAreaCategoryProjection>(entity =>
        {
            entity.ToTable("coverage_area_category_projection");
            entity.HasKey(category => new { category.CoverageAreaId, category.CategoryCode });
            entity.Property(category => category.CoverageAreaId).HasColumnName("coverage_area_id");
            entity.Property(category => category.CategoryCode).HasColumnName("category_code").HasMaxLength(64);

            entity.HasIndex(category => category.CategoryCode)
                .HasDatabaseName("ix_coverage_area_category_projection_category");
        });

        modelBuilder.Entity<SlaRuleProjection>(entity =>
        {
            entity.ToTable("sla_rule_projection");
            entity.HasKey(rule => rule.Id);
            entity.Property(rule => rule.Id).HasColumnName("id");
            entity.Property(rule => rule.CategoryCode).HasColumnName("category_code").HasMaxLength(64).IsRequired();
            entity.Property(rule => rule.CityCode).HasColumnName("city_code").HasMaxLength(32).IsRequired();
            entity.Property(rule => rule.Priority).HasColumnName("priority").HasMaxLength(32).IsRequired();
            entity.Property(rule => rule.ReactionMinutes).HasColumnName("reaction_minutes").IsRequired();
            entity.Property(rule => rule.ResolutionMinutes).HasColumnName("resolution_minutes").IsRequired();
            entity.Property(rule => rule.IsActive).HasColumnName("is_active").IsRequired();

            entity.HasIndex(rule => new { rule.CityCode, rule.CategoryCode, rule.Priority })
                .HasDatabaseName("ix_sla_rule_projection_lookup");
        });

        modelBuilder.Entity<WorkerProjection>(entity =>
        {
            entity.ToTable("worker_projection");
            entity.HasKey(worker => worker.Id);
            entity.Property(worker => worker.Id).HasColumnName("id");
            entity.Property(worker => worker.OrganizationId).HasColumnName("organization_id").IsRequired();
            entity.Property(worker => worker.DisplayName).HasColumnName("display_name").HasMaxLength(200).IsRequired();
            entity.Property(worker => worker.Role).HasColumnName("role").HasMaxLength(32).IsRequired();
            entity.Property(worker => worker.CanBeLead).HasColumnName("can_be_lead").IsRequired();
            entity.Property(worker => worker.Status).HasColumnName("status").HasMaxLength(32).IsRequired();

            entity.HasIndex(worker => new { worker.OrganizationId, worker.Status })
                .HasDatabaseName("ix_worker_projection_organization_status");
        });

        modelBuilder.Entity<TeamProjection>(entity =>
        {
            entity.ToTable("team_projection");
            entity.HasKey(team => team.Id);
            entity.Property(team => team.Id).HasColumnName("id");
            entity.Property(team => team.OrganizationId).HasColumnName("organization_id").IsRequired();
            entity.Property(team => team.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            entity.Property(team => team.Kind).HasColumnName("kind").HasMaxLength(32).IsRequired();
            entity.Property(team => team.ForemanUserId).HasColumnName("foreman_user_id");
            entity.Property(team => team.MemberCount).HasColumnName("member_count").IsRequired();
            entity.Property(team => team.IsActive).HasColumnName("is_active").IsRequired();

            entity.HasIndex(team => team.OrganizationId).HasDatabaseName("ix_team_projection_organization");
        });

        modelBuilder.Entity<TeamMemberProjection>(entity =>
        {
            entity.ToTable("team_member_projection");
            entity.HasKey(member => new { member.TeamId, member.EmployeeId });
            entity.Property(member => member.TeamId).HasColumnName("team_id");
            entity.Property(member => member.EmployeeId).HasColumnName("employee_id");
            entity.Property(member => member.RoleInTeam).HasColumnName("role_in_team").HasMaxLength(32).IsRequired();
            entity.Property(member => member.IsActive).HasColumnName("is_active").IsRequired();
            entity.Property(member => member.JoinedAt).HasColumnName("joined_at").IsRequired();
            entity.Property(member => member.LeftAt).HasColumnName("left_at");

            entity.HasIndex(member => member.EmployeeId).HasDatabaseName("ix_team_member_projection_employee");
        });

        return modelBuilder;
    }
}
