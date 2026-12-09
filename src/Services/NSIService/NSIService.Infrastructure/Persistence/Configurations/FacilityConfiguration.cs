using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Assets;
using NSIService.Domain.Catalog;
using NSIService.Domain.Cities;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>facility</c>.
/// </summary>
public sealed class FacilityConfiguration : IEntityTypeConfiguration<Facility>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Facility> builder)
    {
        builder.ToTable("facility");

        builder.HasKey(facility => facility.Id);
        builder.Property(facility => facility.Id).HasColumnName("id");
        builder.Property(facility => facility.CityId).HasColumnName("city_id").IsRequired();
        builder.Property(facility => facility.AssetKindCode).HasColumnName("asset_kind_code").HasMaxLength(64).IsRequired();
        builder.Property(facility => facility.ParentRefId).HasColumnName("parent_ref_id");
        builder.Property(facility => facility.Name).HasColumnName("name").HasMaxLength(300).IsRequired();
        builder.Property(facility => facility.Description).HasColumnName("description").HasMaxLength(2000);
        builder.Property(facility => facility.LengthMeters).HasColumnName("length_meters").HasPrecision(12, 2);
        builder.Property(facility => facility.AreaSqm).HasColumnName("area_sqm").HasPrecision(14, 2);
        builder.Property(facility => facility.Floors).HasColumnName("floors");
        builder.Property(facility => facility.YearBuilt).HasColumnName("year_built");
        builder.Property(facility => facility.StreetId).HasColumnName("street_id");
        builder.Property(facility => facility.LocationText).HasColumnName("location_text").HasMaxLength(500);
        builder.Property(facility => facility.CatalogVersionId).HasColumnName("catalog_version_id");
        builder.Property(facility => facility.Location).HasColumnName("location").HasColumnType("geometry (point)");
        builder.Property(facility => facility.IsActive).HasColumnName("is_active").IsRequired();
        builder.Property(facility => facility.UpdatedAt).HasColumnName("updated_at").IsRequired();

        builder.HasIndex(facility => new { facility.CityId, facility.IsActive }).HasDatabaseName("ix_facility_city_active");
        builder.HasIndex(facility => facility.AssetKindCode).HasDatabaseName("ix_facility_asset_kind");
        builder.HasIndex(facility => facility.StreetId).HasDatabaseName("ix_facility_street");
        builder.HasIndex(facility => facility.Location).HasDatabaseName("ix_facility_location").HasMethod("gist");

        builder
            .HasOne<City>()
            .WithMany()
            .HasForeignKey(facility => facility.CityId)
            .HasConstraintName("fk_facility_city")
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<AssetKind>()
            .WithMany()
            .HasForeignKey(facility => facility.AssetKindCode)
            .HasConstraintName("fk_facility_asset_kind")
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<Street>()
            .WithMany()
            .HasForeignKey(facility => facility.StreetId)
            .HasConstraintName("fk_facility_street")
            .OnDelete(DeleteBehavior.SetNull);

        builder
            .HasOne<CatalogVersion>()
            .WithMany()
            .HasForeignKey(facility => facility.CatalogVersionId)
            .HasConstraintName("fk_facility_catalog_version")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
