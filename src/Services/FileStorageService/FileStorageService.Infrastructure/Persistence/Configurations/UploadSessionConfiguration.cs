using FileStorageService.Domain.Uploads;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FileStorageService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Конфигурация таблицы <c>upload_session</c>: выданные разрешения на загрузку.
/// </summary>
public sealed class UploadSessionConfiguration : IEntityTypeConfiguration<UploadSession>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<UploadSession> builder)
    {
        builder.ToTable("upload_session");

        builder.HasKey(session => session.Id);

        builder.Property(session => session.Id).HasColumnName("id");
        builder.Property(session => session.OwnerId).HasColumnName("owner_id").IsRequired();
        builder.Property(session => session.OwnerTenantId).HasColumnName("owner_tenant_id").HasMaxLength(64);
        builder.Property(session => session.IntendedKind).HasColumnName("intended_kind").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(session => session.DeclaredContentType).HasColumnName("declared_content_type").HasMaxLength(128).IsRequired();
        builder.Property(session => session.DeclaredSizeBytes).HasColumnName("declared_size_bytes").IsRequired();
        builder.Property(session => session.ObjectKey).HasColumnName("object_key").HasMaxLength(512).IsRequired();
        builder.Property(session => session.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(session => session.IssuedAt).HasColumnName("issued_at").IsRequired();
        builder.Property(session => session.ExpiresAt).HasColumnName("expires_at").IsRequired();
        builder.Property(session => session.CompletedAt).HasColumnName("completed_at");

        builder.HasIndex(session => session.OwnerId).HasDatabaseName("ix_upload_session_owner");
        builder.HasIndex(session => session.Status).HasDatabaseName("ix_upload_session_status");
        builder.HasIndex(session => session.ExpiresAt).HasDatabaseName("ix_upload_session_expires_at");
        builder.HasIndex(session => new { session.Status, session.ExpiresAt })
            .HasDatabaseName("ix_upload_session_status_expires_at");
    }
}
