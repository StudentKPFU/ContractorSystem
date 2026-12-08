using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Assets;
using NSIService.Domain.Catalog;
using NSIService.Domain.Organizations;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>facility_responsibility</c>.
/// </summary>
public sealed class FacilityResponsibilityConfiguration : IEntityTypeConfiguration<FacilityResponsibility>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<FacilityResponsibility> builder)
    {
        builder.ToTable("facility_responsibility");

        builder.HasKey(responsibility => responsibility.Id);
        builder.Property(responsibility => responsibility.Id).HasColumnName("id");
        builder.Property(responsibility => responsibility.FacilityId).HasColumnName("facility_id").IsRequired();
        builder.Property(responsibility => responsibility.CategoryCode)
            .HasColumnName("category_code").HasMaxLength(64).IsRequired();
        builder.Property(responsibility => responsibility.OrganizationId).HasColumnName("organization_id").IsRequired();
        builder.Property(responsibility => responsibility.Priority).HasColumnName("priority").IsRequired();
        builder.Property(responsibility => responsibility.ValidFrom).HasColumnName("valid_from").IsRequired();
        builder.Property(responsibility => responsibility.ValidTo).HasColumnName("valid_to");
        builder.Property(responsibility => responsibility.AssignedBy)
            .HasColumnName("assigned_by").HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(responsibility => responsibility.CreatedAt).HasColumnName("created_at").IsRequired();

        builder
            .HasIndex(responsibility => new { responsibility.FacilityId, responsibility.CategoryCode })
            .HasDatabaseName("ix_facility_responsibility_facility_category");

        builder
            .HasIndex(responsibility => responsibility.OrganizationId)
            .HasDatabaseName("ix_facility_responsibility_organization");

        // Действующая ответственность (valid_to IS NULL) на пару «объект + категория» только одна.
        builder
            .HasIndex(responsibility => new { responsibility.FacilityId, responsibility.CategoryCode })
            .IsUnique()
            .HasFilter("valid_to IS NULL")
            .HasDatabaseName("uq_facility_responsibility_active");

        builder
            .HasOne<Facility>()
            .WithMany()
            .HasForeignKey(responsibility => responsibility.FacilityId)
            .HasConstraintName("fk_facility_responsibility_facility")
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne<IncidentCategory>()
            .WithMany()
            .HasForeignKey(responsibility => responsibility.CategoryCode)
            .HasPrincipalKey(category => category.Code)
            .HasConstraintName("fk_facility_responsibility_category")
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<Organization>()
            .WithMany()
            .HasForeignKey(responsibility => responsibility.OrganizationId)
            .HasConstraintName("fk_facility_responsibility_organization")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
