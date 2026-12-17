using DispatchService.Domain.WorkOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DispatchService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>work_completion</c>.
/// </summary>
public sealed class WorkCompletionConfiguration : IEntityTypeConfiguration<WorkCompletion>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<WorkCompletion> builder)
    {
        builder.ToTable("work_completion");

        builder.HasKey(completion => completion.Id);
        builder.Property(completion => completion.Id).HasColumnName("id");
        builder.Property(completion => completion.WorkOrderId).HasColumnName("work_order_id").IsRequired();
        builder.Property(completion => completion.SubmittedBy).HasColumnName("submitted_by").IsRequired();
        builder.Property(completion => completion.LeadWorkerId).HasColumnName("lead_worker_id");
        builder.Property(completion => completion.Note).HasColumnName("note").HasMaxLength(WorkCompletion.MaxNoteLength);
        builder.Property(completion => completion.Status)
            .HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(completion => completion.ReviewedBy).HasColumnName("reviewed_by");
        builder.Property(completion => completion.RejectionComment).HasColumnName("rejection_comment");
        builder.Property(completion => completion.ReviewedAt).HasColumnName("reviewed_at");
        builder.Property(completion => completion.SubmittedAt).HasColumnName("submitted_at").IsRequired();

        builder.HasMany(completion => completion.Attachments)
            .WithOne()
            .HasForeignKey(attachment => attachment.CompletionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(completion => completion.Attachments)
            .HasField("_attachments")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
