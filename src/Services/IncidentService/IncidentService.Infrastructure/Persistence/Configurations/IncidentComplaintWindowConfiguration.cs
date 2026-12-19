using IncidentService.Domain.Incidents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IncidentService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>incident_complaint_window</c>.
/// </summary>
public sealed class IncidentComplaintWindowConfiguration : IEntityTypeConfiguration<IncidentComplaintWindow>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<IncidentComplaintWindow> builder)
    {
        builder.ToTable("incident_complaint_window", table =>
        {
            table.HasCheckConstraint(
                "ck_incident_complaint_window_expires",
                "expires_at > opened_at");
        });

        builder.HasKey(window => window.Id);

        builder.Property(window => window.Id).HasColumnName("id");
        builder.Property(window => window.IncidentId).HasColumnName("incident_id").IsRequired();
        builder.Property(window => window.SourceWorkOrderId).HasColumnName("source_work_order_id").IsRequired();
        builder.Property(window => window.OpenedAt).HasColumnName("opened_at").IsRequired();
        builder.Property(window => window.ExpiresAt).HasColumnName("expires_at").IsRequired();
        builder.Property(window => window.Status)
            .HasColumnName("status").HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(window => window.ClosedAt).HasColumnName("closed_at");

        builder
            .HasIndex(window => new { window.IncidentId, window.SourceWorkOrderId })
            .IsUnique()
            .HasDatabaseName("uq_incident_complaint_window_source");

        builder
            .HasIndex(window => window.IncidentId)
            .IsUnique()
            .HasFilter("status = 'Open'")
            .HasDatabaseName("uq_incident_complaint_window_open");

        builder
            .HasIndex(window => new { window.Status, window.ExpiresAt })
            .HasDatabaseName("ix_incident_complaint_window_status_expires");

        builder
            .HasOne<Incident>()
            .WithMany()
            .HasForeignKey(window => window.IncidentId)
            .HasConstraintName("fk_incident_complaint_window_incident")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
