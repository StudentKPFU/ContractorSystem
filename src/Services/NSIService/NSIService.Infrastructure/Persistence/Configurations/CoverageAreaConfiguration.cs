using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Assets;
using NSIService.Domain.Catalog;
using NSIService.Domain.Cities;
using NSIService.Domain.Organizations;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>coverage_area</c>: зоны обслуживания организаций на PostGIS.
/// </summary>
public sealed class CoverageAreaConfiguration : IEntityTypeConfiguration<CoverageArea>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<CoverageArea> builder)
    {
        builder.ToTable("coverage_area", table =>
        {
            table.HasCheckConstraint(
                "ck_coverage_area_validity",
                "valid_to IS NULL OR valid_to > valid_from");
            table.HasCheckConstraint(
                "ck_coverage_area_priority",
                "priority >= 0");
        });

        builder.HasKey(area => area.Id);
        builder.Property(area => area.Id).HasColumnName("id");
        builder.Property(area => area.CityId).HasColumnName("city_id").IsRequired();
        builder.Property(area => area.OrganizationId).HasColumnName("organization_id").IsRequired();
        builder.Property(area => area.Name).HasColumnName("name").HasMaxLength(300).IsRequired();
        builder.Property(area => area.Shape).HasColumnName("shape").HasColumnType("geometry (geometry)").IsRequired();
        builder.Property(area => area.Priority).HasColumnName("priority").IsRequired();
        builder.Property(area => area.CoversAllCategories).HasColumnName("covers_all_categories").IsRequired();
        builder.Property(area => area.ValidFrom).HasColumnName("valid_from").IsRequired();
        builder.Property(area => area.ValidTo).HasColumnName("valid_to");
        builder.Property(area => area.CatalogVersionId).HasColumnName("catalog_version_id");

        builder
            .HasMany(area => area.Categories)
            .WithOne()
            .HasForeignKey(category => category.CoverageAreaId)
            .HasConstraintName("fk_coverage_area_category_area")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(area => area.Categories).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(area => area.Shape).HasDatabaseName("ix_coverage_area_shape").HasMethod("gist");
        builder.HasIndex(area => area.OrganizationId).HasDatabaseName("ix_coverage_area_organization");
        builder.HasIndex(area => area.CityId).HasDatabaseName("ix_coverage_area_city");

        builder
            .HasOne<City>()
            .WithMany()
            .HasForeignKey(area => area.CityId)
            .HasConstraintName("fk_coverage_area_city")
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<Organization>()
            .WithMany()
            .HasForeignKey(area => area.OrganizationId)
            .HasConstraintName("fk_coverage_area_organization")
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<CatalogVersion>()
            .WithMany()
            .HasForeignKey(area => area.CatalogVersionId)
            .HasConstraintName("fk_coverage_area_catalog_version")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
