using IncidentService.Domain.Incidents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IncidentService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>resident_decision</c>.
/// </summary>
public sealed class ResidentDecisionConfiguration : IEntityTypeConfiguration<ResidentDecision>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ResidentDecision> builder)
    {
        builder.ToTable("resident_decision", table =>
        {
            table.HasCheckConstraint(
                "ck_resident_decision_rejected_comment",
                "decision <> 'Rejected' OR comment IS NOT NULL");
        });

        builder.HasKey(decision => decision.Id);

        builder.Property(decision => decision.Id).HasColumnName("id");
        builder.Property(decision => decision.IncidentId).HasColumnName("incident_id").IsRequired();
        builder.Property(decision => decision.ComplaintWindowId).HasColumnName("complaint_window_id").IsRequired();
        builder.Property(decision => decision.ResidentId).HasColumnName("resident_id").IsRequired();
        builder.Property(decision => decision.Decision)
            .HasColumnName("decision").HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(decision => decision.Comment).HasColumnName("comment").HasMaxLength(2000);
        builder.Property(decision => decision.DecidedAt).HasColumnName("decided_at").IsRequired();

        builder
            .HasIndex(decision => decision.ComplaintWindowId)
            .IsUnique()
            .HasDatabaseName("uq_resident_decision_window");

        builder
            .HasIndex(decision => decision.IncidentId)
            .HasDatabaseName("ix_resident_decision_incident");

        builder
            .HasOne<Incident>()
            .WithMany()
            .HasForeignKey(decision => decision.IncidentId)
            .HasConstraintName("fk_resident_decision_incident")
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne<IncidentComplaintWindow>()
            .WithMany()
            .HasForeignKey(decision => decision.ComplaintWindowId)
            .HasConstraintName("fk_resident_decision_window")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
