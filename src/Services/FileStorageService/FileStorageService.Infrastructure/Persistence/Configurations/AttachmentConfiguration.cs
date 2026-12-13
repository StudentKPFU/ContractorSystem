using FileStorageService.Domain.Attachments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FileStorageService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>attachment</c>: метаданные подтверждённых вложений.
/// </summary>
public sealed class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        builder.ToTable("attachment");

        builder.HasKey(attachment => attachment.Id);

        builder.Property(attachment => attachment.Id).HasColumnName("id");
        builder.Property(attachment => attachment.OwnerId).HasColumnName("owner_id").IsRequired();
        builder.Property(attachment => attachment.OwnerTenantId).HasColumnName("owner_tenant_id").HasMaxLength(64);
        builder.Property(attachment => attachment.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(attachment => attachment.Bucket).HasColumnName("bucket").HasMaxLength(64).IsRequired();
        builder.Property(attachment => attachment.ObjectKey).HasColumnName("object_key").HasMaxLength(512).IsRequired();
        builder.Property(attachment => attachment.ContentType).HasColumnName("content_type").HasMaxLength(128).IsRequired();
        builder.Property(attachment => attachment.SizeBytes).HasColumnName("size_bytes").IsRequired();
        builder.Property(attachment => attachment.ChecksumSha256).HasColumnName("checksum_sha256").HasMaxLength(64).IsRequired();
        builder.Property(attachment => attachment.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(attachment => attachment.BoundEntityId).HasColumnName("bound_entity_id");
        builder.Property(attachment => attachment.BoundEntityType).HasColumnName("bound_entity_type").HasMaxLength(32);
        builder.Property(attachment => attachment.IsConfirmedByClient).HasColumnName("is_confirmed_by_client").IsRequired();
        builder.Property(attachment => attachment.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(attachment => attachment.ExpiresAt).HasColumnName("expires_at");

        builder.HasIndex(attachment => attachment.OwnerId).HasDatabaseName("ix_attachment_owner");
        builder.HasIndex(attachment => attachment.Status).HasDatabaseName("ix_attachment_status");
    }
}
