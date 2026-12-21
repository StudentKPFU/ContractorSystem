using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Assets;
using NSIService.Domain.Cities;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>street</c>.
/// </summary>
public sealed class StreetConfiguration : IEntityTypeConfiguration<Street>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Street> builder)
    {
        builder.ToTable("street");

        builder.HasKey(street => street.Id);
        builder.Property(street => street.Id).HasColumnName("id");
        builder.Property(street => street.CityId).HasColumnName("city_id").IsRequired();
        builder.Property(street => street.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(street => street.NameFull).HasColumnName("name_full").HasMaxLength(300);
        builder.Property(street => street.Centerline).HasColumnName("centerline").HasColumnType("geometry (geometry)");
        builder.Property(street => street.IsActive).HasColumnName("is_active").IsRequired();

        builder.HasIndex(street => new { street.CityId, street.Name }).HasDatabaseName("ix_street_city_name");
        builder.HasIndex(street => street.Centerline).HasDatabaseName("ix_street_centerline").HasMethod("gist");

        builder
            .HasOne<City>()
            .WithMany()
            .HasForeignKey(street => street.CityId)
            .HasConstraintName("fk_street_city")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
