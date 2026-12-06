using IncidentService.Domain.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IncidentService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>report_attachment</c>: ссылки обращения на файлы.
/// </summary>
public sealed class ReportAttachmentConfiguration : IEntityTypeConfiguration<ReportAttachment>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ReportAttachment> builder)
    {
        builder.ToTable("report_attachment");

        builder.HasKey(attachment => new { attachment.ReportId, attachment.AttachmentId });

        builder.Property(attachment => attachment.ReportId).HasColumnName("report_id");
        builder.Property(attachment => attachment.AttachmentId).HasColumnName("attachment_id");
        builder.Property(attachment => attachment.CreatedAt).HasColumnName("created_at").IsRequired();
    }
}
