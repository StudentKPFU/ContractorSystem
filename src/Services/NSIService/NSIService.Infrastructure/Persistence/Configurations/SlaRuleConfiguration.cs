using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Catalog;
using NSIService.Domain.Cities;
using NSIService.Domain.Sla;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>sla_rule</c>.
/// </summary>
public sealed class SlaRuleConfiguration : IEntityTypeConfiguration<SlaRule>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SlaRule> builder)
    {
        builder.ToTable("sla_rule");

        builder.HasKey(rule => rule.Id);
        builder.Property(rule => rule.Id).HasColumnName("id");
        builder.Property(rule => rule.CategoryCode).HasColumnName("category_code").HasMaxLength(64).IsRequired();
        builder.Property(rule => rule.CityCode).HasColumnName("city_code").HasMaxLength(32).IsRequired();
        builder.Property(rule => rule.Priority)
            .HasColumnName("priority").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(rule => rule.ReactionMinutes).HasColumnName("reaction_minutes").IsRequired();
        builder.Property(rule => rule.ResolutionMinutes).HasColumnName("resolution_minutes").IsRequired();
        builder.Property(rule => rule.CatalogVersionId).HasColumnName("catalog_version_id");
        builder.Property(rule => rule.ValidFrom).HasColumnName("valid_from").IsRequired();
        builder.Property(rule => rule.IsActive).HasColumnName("is_active").IsRequired();

        builder
            .HasIndex(rule => new { rule.CityCode, rule.CategoryCode, rule.Priority })
            .HasDatabaseName("ix_sla_rule_lookup");

        builder
            .HasOne<IncidentCategory>()
            .WithMany()
            .HasForeignKey(rule => rule.CategoryCode)
            .HasPrincipalKey(category => category.Code)
            .HasConstraintName("fk_sla_rule_category")
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<City>()
            .WithMany()
            .HasForeignKey(rule => rule.CityCode)
            .HasPrincipalKey(city => city.Code)
            .HasConstraintName("fk_sla_rule_city")
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<CatalogVersion>()
            .WithMany()
            .HasForeignKey(rule => rule.CatalogVersionId)
            .HasConstraintName("fk_sla_rule_catalog_version")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
