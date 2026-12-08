using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Organizations;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>organization_type</c>.
/// </summary>
public sealed class OrganizationTypeConfiguration : IEntityTypeConfiguration<OrganizationType>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<OrganizationType> builder)
    {
        builder.ToTable("organization_type");

        builder.HasKey(type => type.Code);
        builder.Property(type => type.Code).HasColumnName("code").HasMaxLength(64);
        builder.Property(type => type.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(type => type.CanOwnCoverage).HasColumnName("can_own_coverage").IsRequired();
        builder.Property(type => type.CanReceiveFromDispatch).HasColumnName("can_receive_from_dispatch").IsRequired();
        builder.Property(type => type.IsActive).HasColumnName("is_active").IsRequired();
    }
}
