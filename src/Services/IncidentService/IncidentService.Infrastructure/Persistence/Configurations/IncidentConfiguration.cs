using IncidentService.Domain.Incidents;
using IncidentService.Domain.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IncidentService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>incident</c>.
/// </summary>
public sealed class IncidentConfiguration : IEntityTypeConfiguration<Incident>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Incident> builder)
    {
        builder.ToTable("incident");

        builder.HasKey(incident => incident.Id);

        builder.Property(incident => incident.Id).HasColumnName("id");
        builder.Property(incident => incident.ReportId).HasColumnName("report_id").IsRequired();
        builder.Property(incident => incident.CategoryCode).HasColumnName("category_code").HasMaxLength(64).IsRequired();
        builder.Property(incident => incident.AssetKindCode).HasColumnName("asset_kind_code").HasMaxLength(64);
        builder.Property(incident => incident.AddressText).HasColumnName("address_text").HasMaxLength(500);
        builder.Property(incident => incident.UpdatedAt).HasColumnName("updated_at").IsRequired();
        builder.Property(incident => incident.AssetId).HasColumnName("asset_id");
        builder.Property(incident => incident.Latitude).HasColumnName("latitude").IsRequired();
        builder.Property(incident => incident.Longitude).HasColumnName("longitude").IsRequired();
        builder.Property(incident => incident.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(incident => incident.CloseReason).HasColumnName("close_reason").HasConversion<string>().HasMaxLength(32);
        builder.Property(incident => incident.CloseComment).HasColumnName("close_comment").HasMaxLength(2000);
        builder.Property(incident => incident.RegisteredAt).HasColumnName("registered_at").IsRequired();
        builder.Property(incident => incident.ResolvedAt).HasColumnName("resolved_at");
        builder.Property(incident => incident.ClosedAt).HasColumnName("closed_at");

        // Одно обращение даёт ровно один инцидент.
        builder.HasIndex(incident => incident.ReportId).IsUnique().HasDatabaseName("uq_incident_report_id");

        builder
            .HasOne<Report>()
            .WithMany()
            .HasForeignKey(incident => incident.ReportId)
            .HasConstraintName("fk_incident_report")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
