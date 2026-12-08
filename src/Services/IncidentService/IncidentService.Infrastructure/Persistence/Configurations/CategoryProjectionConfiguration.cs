using IncidentService.Infrastructure.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IncidentService.Infrastructure.Persistence.Configurations;

/// <summary>Конфигурация проекции категорий NSI.</summary>
public sealed class CategoryProjectionConfiguration : IEntityTypeConfiguration<CategoryProjection>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<CategoryProjection> builder)
    {
        builder.ToTable("category_projection");
        builder.HasKey(category => category.Code);
        builder.Property(category => category.Code).HasColumnName("code").HasMaxLength(64);
        builder.Property(category => category.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(category => category.IsActive).HasColumnName("is_active").IsRequired();
    }
}

/// <summary>Конфигурация состояния синхронизации категорий.</summary>
public sealed class CategoryProjectionStateConfiguration : IEntityTypeConfiguration<CategoryProjectionState>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<CategoryProjectionState> builder)
    {
        builder.ToTable("category_projection_state");
        builder.HasKey(state => state.Scope);
        builder.Property(state => state.Scope).HasColumnName("scope").HasMaxLength(64);
        builder.Property(state => state.Version).HasColumnName("version").IsRequired();
        builder.Property(state => state.Checksum).HasColumnName("checksum").HasMaxLength(128).IsRequired();
        builder.Property(state => state.SyncedAt).HasColumnName("synced_at").IsRequired();
    }
}
