using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Assets;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>asset_kind</c>.
/// </summary>
public sealed class AssetKindConfiguration : IEntityTypeConfiguration<AssetKind>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AssetKind> builder)
    {
        builder.ToTable("asset_kind");

        builder.HasKey(kind => kind.Code);
        builder.Property(kind => kind.Code).HasColumnName("code").HasMaxLength(64);
        builder.Property(kind => kind.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(kind => kind.GeometryKind)
            .HasColumnName("geometry_kind").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(kind => kind.CategoryGroup).HasColumnName("category_group").HasMaxLength(64).IsRequired();
        builder.Property(kind => kind.HasFloors).HasColumnName("has_floors").IsRequired();
        builder.Property(kind => kind.HasLength).HasColumnName("has_length").IsRequired();
        builder.Property(kind => kind.IsActive).HasColumnName("is_active").IsRequired();
    }
}
