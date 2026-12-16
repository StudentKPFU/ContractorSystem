using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DispatchService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>work_order_assignment</c>.
/// </summary>
public sealed class WorkOrderAssignmentConfiguration : IEntityTypeConfiguration<WorkOrderAssignment>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<WorkOrderAssignment> builder)
    {
        builder.ToTable("work_order_assignment");

        builder.HasKey(assignment => assignment.Id);
        builder.Property(assignment => assignment.Id).HasColumnName("id");
        builder.Property(assignment => assignment.WorkOrderId).HasColumnName("work_order_id").IsRequired();
        builder.Property(assignment => assignment.ContractorId).HasColumnName("contractor_id").IsRequired();
        builder.Property(assignment => assignment.TeamId).HasColumnName("team_id");
        builder.Property(assignment => assignment.TargetKind)
            .HasColumnName("target_kind").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(assignment => assignment.Status)
            .HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(assignment => assignment.AssignedAt).HasColumnName("assigned_at").IsRequired();
        builder.Property(assignment => assignment.ClosedAt).HasColumnName("closed_at");

        builder.HasMany(assignment => assignment.Workers)
            .WithOne()
            .HasForeignKey(worker => worker.AssignmentId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(assignment => assignment.Workers)
            .HasField("_workers")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(assignment => new { assignment.WorkOrderId, assignment.Status })
            .HasDatabaseName("ix_work_order_assignment_work_order_status");

        builder.HasIndex(assignment => assignment.WorkOrderId)
            .IsUnique()
            .HasFilter("status = 'Assigned'")
            .HasDatabaseName("uq_work_order_active_assignment");
    }
}
