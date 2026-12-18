using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DispatchService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>sla_violation</c>.
/// </summary>
public sealed class SlaViolationConfiguration : IEntityTypeConfiguration<SlaViolation>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SlaViolation> builder)
    {
        builder.ToTable("sla_violation", table =>
        {
            table.HasCheckConstraint(
                "ck_sla_violation_deadline_before_detection",
                "deadline_at < detected_at");
            table.HasCheckConstraint(
                "ck_sla_violation_overdue_minutes",
                "overdue_minutes >= 0");
        });

        builder.HasKey(violation => violation.Id);

        builder.Property(violation => violation.Id).HasColumnName("id");
        builder.Property(violation => violation.SlaIntervalId).HasColumnName("sla_interval_id").IsRequired();
        builder.Property(violation => violation.WorkOrderId).HasColumnName("work_order_id").IsRequired();
        builder.Property(violation => violation.ContractorId).HasColumnName("contractor_id").IsRequired();
        builder.Property(violation => violation.BreachType)
            .HasColumnName("breach_type").HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(violation => violation.DeadlineAt).HasColumnName("deadline_at").IsRequired();
        builder.Property(violation => violation.DetectedAt).HasColumnName("detected_at").IsRequired();
        builder.Property(violation => violation.OverdueMinutes).HasColumnName("overdue_minutes").IsRequired();

        builder
            .HasIndex(violation => violation.SlaIntervalId)
            .IsUnique()
            .HasDatabaseName("uq_sla_violation_sla_interval");

        builder
            .HasIndex(violation => new { violation.WorkOrderId, violation.DetectedAt })
            .HasDatabaseName("ix_sla_violation_work_order_detected");

        builder
            .HasOne<SlaInterval>()
            .WithMany()
            .HasForeignKey(violation => violation.SlaIntervalId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
