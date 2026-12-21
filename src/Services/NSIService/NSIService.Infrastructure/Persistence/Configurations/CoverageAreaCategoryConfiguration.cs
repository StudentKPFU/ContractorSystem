using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Assets;
using NSIService.Domain.Catalog;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>coverage_area_category</c>.
/// </summary>
public sealed class CoverageAreaCategoryConfiguration : IEntityTypeConfiguration<CoverageAreaCategory>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<CoverageAreaCategory> builder)
    {
        builder.ToTable("coverage_area_category");
        builder.HasKey(category => new { category.CoverageAreaId, category.CategoryCode });
        builder.Property(category => category.CoverageAreaId).HasColumnName("coverage_area_id");
        builder.Property(category => category.CategoryCode).HasColumnName("category_code").HasMaxLength(64);

        builder
            .HasOne<IncidentCategory>()
            .WithMany()
            .HasForeignKey(category => category.CategoryCode)
            .HasPrincipalKey(incidentCategory => incidentCategory.Code)
            .HasConstraintName("fk_coverage_area_category_code")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
