using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DispatchService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>sla_interval</c>.
/// </summary>
public sealed class SlaIntervalConfiguration : IEntityTypeConfiguration<SlaInterval>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SlaInterval> builder)
    {
        builder.ToTable("sla_interval", table =>
        {
            table.HasCheckConstraint(
                "ck_sla_interval_deadlines",
                "resolution_deadline >= reaction_deadline");
            table.HasCheckConstraint(
                "ck_sla_interval_stop",
                "(stopped_at IS NULL) = (stop_reason IS NULL)");
            table.HasCheckConstraint(
                "ck_sla_interval_interval_index",
                "interval_index >= 1");
        });

        builder.HasKey(interval => interval.Id);

        builder.Property(interval => interval.Id).HasColumnName("id");
        builder.Property(interval => interval.WorkOrderId).HasColumnName("work_order_id").IsRequired();
        builder.Property(interval => interval.IntervalIndex).HasColumnName("interval_index").IsRequired();
        builder.Property(interval => interval.SlaRuleId).HasColumnName("sla_rule_id").IsRequired();
        builder.Property(interval => interval.Priority).HasColumnName("priority").HasMaxLength(32).IsRequired();
        builder.Property(interval => interval.TriggerEventId).HasColumnName("trigger_event_id").IsRequired();
        builder.Property(interval => interval.StartedAt).HasColumnName("started_at").IsRequired();
        builder.Property(interval => interval.ReactionDeadline).HasColumnName("reaction_deadline").IsRequired();
        builder.Property(interval => interval.ResolutionDeadline).HasColumnName("resolution_deadline").IsRequired();
        builder.Property(interval => interval.StoppedAt).HasColumnName("stopped_at");
        builder.Property(interval => interval.StopReason)
            .HasColumnName("stop_reason").HasConversion<string>().HasMaxLength(32);
        builder.Property(interval => interval.ReactionMetAt).HasColumnName("reaction_met_at");

        builder
            .HasIndex(interval => new { interval.WorkOrderId, interval.IntervalIndex })
            .IsUnique()
            .HasDatabaseName("uq_sla_interval_work_order_index");

        builder
            .HasIndex(interval => interval.WorkOrderId)
            .IsUnique()
            .HasFilter("stopped_at IS NULL")
            .HasDatabaseName("uq_sla_interval_active");

        builder
            .HasIndex(interval => interval.ReactionDeadline)
            .HasFilter("stopped_at IS NULL")
            .HasDatabaseName("ix_sla_interval_active_reaction_deadline");

        builder
            .HasIndex(interval => interval.ResolutionDeadline)
            .HasFilter("stopped_at IS NULL")
            .HasDatabaseName("ix_sla_interval_active_resolution_deadline");
    }
}
