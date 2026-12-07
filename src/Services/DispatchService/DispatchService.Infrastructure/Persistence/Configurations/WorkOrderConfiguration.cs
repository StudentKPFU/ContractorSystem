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
        builder.Property(workOrder => workOrder.AssetId).HasColumnName("asset_id");
        builder.Property(workOrder => workOrder.Latitude).HasColumnName("latitude").IsRequired();
        builder.Property(workOrder => workOrder.Longitude).HasColumnName("longitude").IsRequired();
        builder.Property(workOrder => workOrder.ContractorId).HasColumnName("contractor_id").IsRequired();
        builder.Property(workOrder => workOrder.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(workOrder => workOrder.ProjectionVersion).HasColumnName("projection_version").IsRequired();
        builder.Property(workOrder => workOrder.AssignmentVersion).HasColumnName("assignment_version").IsRequired();
        builder.Property(workOrder => workOrder.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(workOrder => workOrder.UpdatedAt).HasColumnName("updated_at").IsRequired();
        builder.Property(workOrder => workOrder.AssignedAt).HasColumnName("assigned_at").IsRequired();

        // Очередь организации: «мои наряды в работе». Понадобится для W-11.
        builder
            .HasIndex(workOrder => new { workOrder.ContractorId, workOrder.Status })
            .HasDatabaseName("ix_work_order_contractor_status");
    }
}
