using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Catalog;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>incident_category</c>.
/// </summary>
public sealed class IncidentCategoryConfiguration : IEntityTypeConfiguration<IncidentCategory>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<IncidentCategory> builder)
    {
        builder.ToTable("incident_category");

        builder.HasKey(category => category.Id);
        builder.Property(category => category.Id).HasColumnName("id");
        builder.Property(category => category.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
        builder.Property(category => category.ParentCode).HasColumnName("parent_code").HasMaxLength(64);
        builder.Property(category => category.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(category => category.DefaultPriority)
            .HasColumnName("default_priority").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(category => category.DuplicateWindowHours)
            .HasColumnName("duplicate_window_hours").IsRequired();
        builder.Property(category => category.DuplicateRadiusMeters)
            .HasColumnName("duplicate_radius_meters").IsRequired();
        builder.Property(category => category.IsActive).HasColumnName("is_active").IsRequired();

        // Код категории — альтернативный ключ: на него ссылаются ответственность за объект и нормативы.
        builder.HasAlternateKey(category => category.Code).HasName("ak_incident_category_code");
    }
}
