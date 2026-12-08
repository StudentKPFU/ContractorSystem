using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NSIService.Domain.Sla;

namespace NSIService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>sla_rule_version</c>.
/// </summary>
public sealed class SlaRuleVersionConfiguration : IEntityTypeConfiguration<SlaRuleVersion>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SlaRuleVersion> builder)
    {
        builder.ToTable("sla_rule_version");

        builder.HasKey(version => version.Id);
        builder.Property(version => version.Id).HasColumnName("id");
        builder.Property(version => version.SlaRuleId).HasColumnName("sla_rule_id").IsRequired();
        builder.Property(version => version.VersionNumber).HasColumnName("version_number").IsRequired();
        builder.Property(version => version.ReactionMinutes).HasColumnName("reaction_minutes").IsRequired();
        builder.Property(version => version.ResolutionMinutes).HasColumnName("resolution_minutes").IsRequired();
        builder.Property(version => version.ChangedAt).HasColumnName("changed_at").IsRequired();
        builder.Property(version => version.ChangedBy).HasColumnName("changed_by").HasMaxLength(200).IsRequired();

        builder
            .HasIndex(version => new { version.SlaRuleId, version.VersionNumber })
            .IsUnique()
            .HasDatabaseName("uq_sla_rule_version");

        builder
            .HasOne<SlaRule>()
            .WithMany()
            .HasForeignKey(version => version.SlaRuleId)
            .HasConstraintName("fk_sla_rule_version_rule")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
