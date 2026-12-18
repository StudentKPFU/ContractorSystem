using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DispatchService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>work_order_worker</c>.
/// </summary>
public sealed class WorkOrderWorkerConfiguration : IEntityTypeConfiguration<WorkOrderWorker>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<WorkOrderWorker> builder)
    {
        builder.ToTable("work_order_worker");

        builder.HasKey(worker => new { worker.AssignmentId, worker.WorkerId });
        builder.Property(worker => worker.AssignmentId).HasColumnName("assignment_id");
        builder.Property(worker => worker.WorkerId).HasColumnName("worker_id");
        builder.Property(worker => worker.Role)
            .HasColumnName("role").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(worker => worker.AssignedAt).HasColumnName("assigned_at").IsRequired();

        builder.HasIndex(worker => worker.WorkerId)
            .HasDatabaseName("ix_work_order_worker_worker");
    }
}
