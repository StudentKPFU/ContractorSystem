using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Cities;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>city</c>.
/// </summary>
public sealed class CityConfiguration : IEntityTypeConfiguration<City>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<City> builder)
    {
        builder.ToTable("city");

        builder.HasKey(city => city.Id);
        builder.Property(city => city.Id).HasColumnName("id");
        builder.Property(city => city.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        builder.Property(city => city.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(city => city.Timezone).HasColumnName("timezone").HasMaxLength(64).IsRequired();
        builder.Property(city => city.Boundary).HasColumnName("boundary").HasColumnType("geometry (geometry)");
        builder.Property(city => city.IsActive).HasColumnName("is_active").IsRequired();

        builder.HasIndex(city => city.Boundary).HasDatabaseName("ix_city_boundary").HasMethod("gist");

        // Код города — альтернативный ключ: он уникален и на него ссылаются нормативы SLA.
        builder.HasAlternateKey(city => city.Code).HasName("ak_city_code");
    }
}
