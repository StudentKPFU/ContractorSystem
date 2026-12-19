using DispatchService.Domain.Reviews;
using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DispatchService.Infrastructure.Persistence.Configurations;

/// <summary>Конфигурация таблицы <c>manual_review</c>.</summary>
public sealed class ManualReviewConfiguration : IEntityTypeConfiguration<ManualReview>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ManualReview> builder)
    {
        builder.ToTable("manual_review", table =>
        {
            table.HasCheckConstraint(
                "ck_manual_review_decided_fields",
                "(status = 'Open' AND decision IS NULL AND decision_reason IS NULL AND decided_by IS NULL AND decided_at IS NULL)"
                + " OR (status = 'Decided' AND decision IS NOT NULL AND decision_reason IS NOT NULL AND decided_by IS NOT NULL AND decided_at IS NOT NULL)");
            table.HasCheckConstraint(
                "ck_manual_review_reassign",
                "decision IS DISTINCT FROM 'ReassignContractor'"
                + " OR (new_contractor_id IS NOT NULL AND result_work_order_id IS NOT NULL)");
        });

        builder.HasKey(review => review.Id);
        builder.Property(review => review.Id).HasColumnName("id");
        builder.Property(review => review.WorkOrderId).HasColumnName("work_order_id").IsRequired();
        builder.Property(review => review.IncidentId).HasColumnName("incident_id").IsRequired();
        builder.Property(review => review.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(review => review.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(review => review.Reason).HasColumnName("reason").HasMaxLength(2000).IsRequired();
        builder.Property(review => review.ResidentComment).HasColumnName("resident_comment").HasMaxLength(2000);
        builder.Property(review => review.Decision).HasColumnName("decision").HasConversion<string>().HasMaxLength(32);
        builder.Property(review => review.DecisionReason).HasColumnName("decision_reason").HasMaxLength(2000);
        builder.Property(review => review.NewContractorId).HasColumnName("new_contractor_id");
        builder.Property(review => review.ResultWorkOrderId).HasColumnName("result_work_order_id");
        builder.Property(review => review.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(review => review.DecidedBy).HasColumnName("decided_by");
        builder.Property(review => review.DecidedAt).HasColumnName("decided_at");

        builder
            .HasOne<WorkOrder>()
            .WithMany()
            .HasForeignKey(review => review.WorkOrderId)
            .HasConstraintName("fk_manual_review_work_order")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<WorkOrder>()
            .WithMany()
            .HasForeignKey(review => review.ResultWorkOrderId)
            .HasConstraintName("fk_manual_review_result_work_order")
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasIndex(review => review.WorkOrderId)
            .IsUnique()
            .HasFilter("status = 'Open'")
            .HasDatabaseName("uq_manual_review_open_work_order");
        builder
            .HasIndex(review => new { review.Status, review.Kind, review.CreatedAt })
            .HasDatabaseName("ix_manual_review_queue");
    }
}
