using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Catalog;
using NSIService.Domain.Employees;
using NSIService.Domain.Organizations;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>contractor_team_ref</c>.
/// </summary>
public sealed class ContractorTeamConfiguration : IEntityTypeConfiguration<ContractorTeam>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ContractorTeam> builder)
    {
        builder.ToTable("contractor_team_ref");

        builder.HasKey(team => team.Id);
        builder.Property(team => team.Id).HasColumnName("id");
        builder.Property(team => team.OrganizationId).HasColumnName("organization_id").IsRequired();
        builder.Property(team => team.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(team => team.Kind)
            .HasColumnName("kind").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(team => team.ForemanUserId).HasColumnName("foreman_user_id");
        builder.Property(team => team.MemberCount).HasColumnName("member_count").IsRequired();
        builder.Property(team => team.CatalogVersionId).HasColumnName("catalog_version_id");
        builder.Property(team => team.IsActive).HasColumnName("is_active").IsRequired();

        builder.HasIndex(team => team.OrganizationId).HasDatabaseName("ix_contractor_team_organization");

        builder
            .HasOne<Organization>()
            .WithMany()
            .HasForeignKey(team => team.OrganizationId)
            .HasConstraintName("fk_contractor_team_organization")
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<CatalogVersion>()
            .WithMany()
            .HasForeignKey(team => team.CatalogVersionId)
            .HasConstraintName("fk_contractor_team_catalog_version")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
