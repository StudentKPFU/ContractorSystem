using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DispatchService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>work_completion_attachment</c>.
/// </summary>
public sealed class WorkCompletionAttachmentConfiguration : IEntityTypeConfiguration<WorkCompletionAttachment>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<WorkCompletionAttachment> builder)
    {
        builder.ToTable("work_completion_attachment");

        builder.HasKey(attachment => new { attachment.CompletionId, attachment.AttachmentId });
        builder.Property(attachment => attachment.CompletionId).HasColumnName("completion_id");
        builder.Property(attachment => attachment.AttachmentId).HasColumnName("attachment_id");
    }
}
