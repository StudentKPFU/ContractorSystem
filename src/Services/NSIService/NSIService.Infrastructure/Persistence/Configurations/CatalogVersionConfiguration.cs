using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Catalog;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>nsi_catalog_version</c>.
/// </summary>
public sealed class CatalogVersionConfiguration : IEntityTypeConfiguration<CatalogVersion>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<CatalogVersion> builder)
    {
        builder.ToTable("nsi_catalog_version");

        builder.HasKey(version => version.Id);
        builder.Property(version => version.Id).HasColumnName("id");
        builder.Property(version => version.Scope).HasColumnName("scope").HasMaxLength(64).IsRequired();
        builder.Property(version => version.VersionNumber).HasColumnName("version_number").IsRequired();
        builder.Property(version => version.PublishedAt).HasColumnName("published_at").IsRequired();
        builder.Property(version => version.PublishedBy).HasColumnName("published_by").HasMaxLength(200).IsRequired();
        builder.Property(version => version.Checksum).HasColumnName("checksum").HasMaxLength(128).IsRequired();

        builder
            .HasIndex(version => new { version.Scope, version.VersionNumber })
            .IsUnique()
            .HasDatabaseName("uq_nsi_catalog_version");
    }
}
