using DispatchService.Domain.Complaints;
using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DispatchService.Infrastructure.Persistence.Configurations;

/// <summary>Конфигурация таблицы <c>resident_complaint</c>.</summary>
public sealed class ResidentComplaintConfiguration : IEntityTypeConfiguration<ResidentComplaint>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ResidentComplaint> builder)
    {
        builder.ToTable("resident_complaint");
        builder.HasKey(complaint => complaint.Id);

        builder.Property(complaint => complaint.Id).HasColumnName("id");
        builder.Property(complaint => complaint.SourceWorkOrderId).HasColumnName("source_work_order_id").IsRequired();
        builder.Property(complaint => complaint.IncidentId).HasColumnName("incident_id").IsRequired();
        builder.Property(complaint => complaint.ResidentId).HasColumnName("resident_id").IsRequired();
        builder.Property(complaint => complaint.Comment).HasColumnName("comment").HasMaxLength(2000);
        builder.Property(complaint => complaint.DecidedAt).HasColumnName("decided_at").IsRequired();
        builder.Property(complaint => complaint.ReceivedAt).HasColumnName("received_at").IsRequired();
        builder.Property(complaint => complaint.SourceEventId).HasColumnName("source_event_id").IsRequired();

        builder
            .HasIndex(complaint => complaint.SourceEventId)
            .IsUnique()
            .HasDatabaseName("uq_resident_complaint_source_event");
        builder
            .HasIndex(complaint => new { complaint.SourceWorkOrderId, complaint.IncidentId })
            .IsUnique()
            .HasDatabaseName("uq_resident_complaint_work_order_incident");
        builder
            .HasIndex(complaint => complaint.IncidentId)
            .HasDatabaseName("ix_resident_complaint_incident");

        builder
            .HasOne<WorkOrder>()
            .WithMany()
            .HasForeignKey(complaint => complaint.SourceWorkOrderId)
            .HasConstraintName("fk_resident_complaint_source_work_order")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
