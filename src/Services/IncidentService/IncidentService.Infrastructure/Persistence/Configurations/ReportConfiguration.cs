using IncidentService.Domain.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IncidentService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>report</c>.
/// </summary>
/// <remarks>
/// Имена таблицы и колонок заданы явно в <c>snake_case</c> — как у общих таблиц <c>outbox</c>/<c>inbox</c>.
/// </remarks>
public sealed class ReportConfiguration : IEntityTypeConfiguration<Report>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Report> builder)
    {
        builder.ToTable("report");

        builder.HasKey(report => report.Id);

        builder.Property(report => report.Id).HasColumnName("id");
        builder.Property(report => report.ResidentId).HasColumnName("resident_id").IsRequired();
        builder.Property(report => report.IdempotencyKey).HasColumnName("idempotency_key").IsRequired();
        builder.Property(report => report.Channel).HasColumnName("channel").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(report => report.CategoryCode).HasColumnName("category_code").HasMaxLength(64).IsRequired();
        builder.Property(report => report.Description).HasColumnName("description").IsRequired();
        builder.Property(report => report.AddressText).HasColumnName("address_text");
        builder.Property(report => report.AssetKindCode).HasColumnName("asset_kind_code").HasMaxLength(64);
        builder.Property(report => report.Latitude).HasColumnName("latitude").IsRequired();
        builder.Property(report => report.Longitude).HasColumnName("longitude").IsRequired();
        builder.Property(report => report.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(report => report.RejectionReason).HasColumnName("rejection_reason");
        builder.Property(report => report.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(report => report.ValidatedAt).HasColumnName("validated_at");

        // Идемпотентность в разрезе жителя: глобально уникальный ключ позволил бы одному жителю
        // прислать ключ другого и получить чужое обращение.
        builder
            .HasIndex(report => new { report.ResidentId, report.IdempotencyKey })
            .IsUnique()
            .HasDatabaseName("uq_report_idempotency");

        builder
            .HasMany(report => report.Attachments)
            .WithOne()
            .HasForeignKey(attachment => attachment.ReportId)
            .HasConstraintName("fk_report_attachment_report")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
