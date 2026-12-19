using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DispatchService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>work_order_incident</c>: связь наряда с инцидентом и снимок его полей.
/// </summary>
public sealed class WorkOrderIncidentConfiguration : IEntityTypeConfiguration<WorkOrderIncident>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<WorkOrderIncident> builder)
    {
        builder.ToTable("work_order_incident");

        builder.HasKey(link => new { link.WorkOrderId, link.IncidentId });

        builder.Property(link => link.WorkOrderId).HasColumnName("work_order_id");
        builder.Property(link => link.IncidentId).HasColumnName("incident_id");
        builder.Property(link => link.IncidentCategory).HasColumnName("incident_category").HasMaxLength(64).IsRequired();
        builder.Property(link => link.IncidentLatitude).HasColumnName("incident_latitude").IsRequired();
        builder.Property(link => link.IncidentLongitude).HasColumnName("incident_longitude").IsRequired();
        builder.Property(link => link.IncidentAssetId).HasColumnName("incident_asset_id");
        builder.Property(link => link.IncidentRegisteredAt).HasColumnName("incident_registered_at").IsRequired();
        builder.Property(link => link.IncidentAddressText).HasColumnName("incident_address_text").HasMaxLength(500);
        builder.Property(link => link.LinkType).HasColumnName("link_type").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(link => link.LinkedBy).HasColumnName("linked_by").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(link => link.LinkReason).HasColumnName("link_reason");
        builder.Property(link => link.LinkedAt).HasColumnName("linked_at").IsRequired();

        // Поиск наряда по инциденту. Не уникальный: возобновление работ создаёт новый наряд
        // на тот же инцидент (BR-CLO-05).
        builder.HasIndex(link => link.IncidentId).HasDatabaseName("ix_work_order_incident_incident_id");

        builder
            .HasOne<WorkOrder>()
            .WithMany()
            .HasForeignKey(link => link.WorkOrderId)
            .HasConstraintName("fk_work_order_incident_work_order")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
