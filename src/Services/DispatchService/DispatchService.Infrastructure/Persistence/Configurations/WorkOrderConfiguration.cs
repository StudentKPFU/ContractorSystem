using DispatchService.Domain.Complaints;
using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DispatchService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>work_order</c>.
/// </summary>
public sealed class WorkOrderConfiguration : IEntityTypeConfiguration<WorkOrder>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<WorkOrder> builder)
    {
        builder.ToTable("work_order");

        builder.HasKey(workOrder => workOrder.Id);

        builder.Property(workOrder => workOrder.Id).HasColumnName("id");
        builder.Property(workOrder => workOrder.PrimaryIncidentId).HasColumnName("primary_incident_id").IsRequired();
        builder.Property(workOrder => workOrder.CategoryCode).HasColumnName("category_code").HasMaxLength(64).IsRequired();
        builder.Property(workOrder => workOrder.CityCode).HasColumnName("city_code").HasMaxLength(32);
        builder.Property(workOrder => workOrder.AssetId).HasColumnName("asset_id");
        builder.Property(workOrder => workOrder.RoutedFacilityId).HasColumnName("routed_facility_id");
        builder.Property(workOrder => workOrder.AddressText).HasColumnName("address_text").HasMaxLength(500);
        builder.Property(workOrder => workOrder.Latitude).HasColumnName("latitude").IsRequired();
        builder.Property(workOrder => workOrder.Longitude).HasColumnName("longitude").IsRequired();
        builder.Property(workOrder => workOrder.ContractorId).HasColumnName("contractor_id").IsRequired();
        builder.Property(workOrder => workOrder.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(workOrder => workOrder.ProjectionVersion).HasColumnName("projection_version").IsRequired();
        builder.Property(workOrder => workOrder.AssignmentVersion).HasColumnName("assignment_version").IsRequired();
        builder.Property(workOrder => workOrder.Version).HasColumnName("version").IsConcurrencyToken().IsRequired();
        builder.Property(workOrder => workOrder.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(workOrder => workOrder.UpdatedAt).HasColumnName("updated_at").IsRequired();
        builder.Property(workOrder => workOrder.AssignedAt).HasColumnName("assigned_at").IsRequired();
        builder.Property(workOrder => workOrder.AcceptedAt).HasColumnName("accepted_at");
        builder.Property(workOrder => workOrder.AcceptedBy).HasColumnName("accepted_by");
        builder.Property(workOrder => workOrder.RejectedAt).HasColumnName("rejected_at");
        builder.Property(workOrder => workOrder.RejectedBy).HasColumnName("rejected_by");
        builder.Property(workOrder => workOrder.RejectionReason).HasColumnName("rejection_reason");
        builder.Property(workOrder => workOrder.ManualReviewReason).HasColumnName("manual_review_reason");
        builder.Property(workOrder => workOrder.SourceComplaintId).HasColumnName("source_complaint_id");
        builder.Property(workOrder => workOrder.ResolvedAt).HasColumnName("resolved_at");
        builder.Property(workOrder => workOrder.ClosedAt).HasColumnName("closed_at");
        builder.Property(workOrder => workOrder.CloseReason)
            .HasColumnName("close_reason").HasConversion<string>().HasMaxLength(32);

        builder
            .HasMany(workOrder => workOrder.SlaIntervals)
            .WithOne()
            .HasForeignKey(interval => interval.WorkOrderId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(workOrder => workOrder.SlaIntervals)
            .HasField("_slaIntervals")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder
            .HasMany(workOrder => workOrder.Assignments)
            .WithOne()
            .HasForeignKey(assignment => assignment.WorkOrderId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(workOrder => workOrder.Assignments)
            .HasField("_assignments")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder
            .HasMany(workOrder => workOrder.Completions)
            .WithOne()
            .HasForeignKey(completion => completion.WorkOrderId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(workOrder => workOrder.Completions)
            .HasField("_completions")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // Очередь организации: «мои наряды в работе». Понадобится для W-11.
        builder
            .HasIndex(workOrder => new { workOrder.ContractorId, workOrder.Status })
            .HasDatabaseName("ix_work_order_contractor_status");

        builder
            .HasOne<ResidentComplaint>()
            .WithMany()
            .HasForeignKey(workOrder => workOrder.SourceComplaintId)
            .HasConstraintName("fk_work_order_source_complaint")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasIndex(workOrder => workOrder.SourceComplaintId)
            .HasDatabaseName("ix_work_order_source_complaint");
    }
}
