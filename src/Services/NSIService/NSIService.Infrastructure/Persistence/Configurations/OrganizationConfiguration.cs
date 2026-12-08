using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Cities;
using NSIService.Domain.Organizations;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>organization</c>.
/// </summary>
public sealed class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Organization> builder)
    {
        builder.ToTable("organization");

        builder.HasKey(organization => organization.Id);
        builder.Property(organization => organization.Id).HasColumnName("id");
        builder.Property(organization => organization.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        builder.Property(organization => organization.CityId).HasColumnName("city_id").IsRequired();
        builder.Property(organization => organization.OrganizationTypeCode)
            .HasColumnName("organization_type_code").HasMaxLength(64).IsRequired();
        builder.Property(organization => organization.LegalName).HasColumnName("legal_name").HasMaxLength(300).IsRequired();
        builder.Property(organization => organization.Inn).HasColumnName("inn").HasMaxLength(12);
        builder.Property(organization => organization.Kpp).HasColumnName("kpp").HasMaxLength(9);
        builder.Property(organization => organization.Status)
            .HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(organization => organization.IsIndependentCrew)
            .HasColumnName("is_independent_crew").IsRequired();
        builder.Property(organization => organization.ValidFrom).HasColumnName("valid_from").IsRequired();
        builder.Property(organization => organization.ValidTo).HasColumnName("valid_to");

        builder.HasIndex(organization => organization.Code).IsUnique().HasDatabaseName("uq_organization_code");
        builder.HasIndex(organization => organization.CityId).HasDatabaseName("ix_organization_city");

        builder
            .HasOne<City>()
            .WithMany()
            .HasForeignKey(organization => organization.CityId)
            .HasConstraintName("fk_organization_city")
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<OrganizationType>()
            .WithMany()
            .HasForeignKey(organization => organization.OrganizationTypeCode)
            .HasConstraintName("fk_organization_type")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
