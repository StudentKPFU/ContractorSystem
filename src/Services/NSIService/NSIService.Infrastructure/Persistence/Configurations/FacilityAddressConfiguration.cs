using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Assets;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>facility_address</c>.
/// </summary>
public sealed class FacilityAddressConfiguration : IEntityTypeConfiguration<FacilityAddress>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<FacilityAddress> builder)
    {
        builder.ToTable("facility_address");

        builder.HasKey(address => address.Id);
        builder.Property(address => address.Id).HasColumnName("id");
        builder.Property(address => address.FacilityId).HasColumnName("facility_id").IsRequired();
        builder.Property(address => address.Street).HasColumnName("street").HasMaxLength(200).IsRequired();
        builder.Property(address => address.House).HasColumnName("house").HasMaxLength(32).IsRequired();
        builder.Property(address => address.Building).HasColumnName("building").HasMaxLength(32);
        builder.Property(address => address.EntranceInfo).HasColumnName("entrance_info").HasMaxLength(200);
        builder.Property(address => address.PostalCode).HasColumnName("postal_code").HasMaxLength(16);
        builder.Property(address => address.IsPrimary).HasColumnName("is_primary").IsRequired();

        builder.HasIndex(address => address.FacilityId).HasDatabaseName("ix_facility_address_facility");

        // Основной адрес у объекта только один: частичный уникальный индекс по флагу.
        builder
            .HasIndex(address => address.FacilityId)
            .IsUnique()
            .HasFilter("is_primary")
            .HasDatabaseName("uq_facility_address_primary");

        builder
            .HasOne<Facility>()
            .WithMany()
            .HasForeignKey(address => address.FacilityId)
            .HasConstraintName("fk_facility_address_facility")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
