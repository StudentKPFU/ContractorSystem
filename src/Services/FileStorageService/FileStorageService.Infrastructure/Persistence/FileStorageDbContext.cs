using Contracts.Messaging;
using Contracts.Messaging.Outbox;
using FileStorageService.Domain.Attachments;
using FileStorageService.Domain.Uploads;
using FileStorageService.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace FileStorageService.Infrastructure.Persistence;

/// <summary>
/// Контекст базы File Storage Service: метаданные вложений и сессии загрузки.
/// </summary>
/// <remarks>
/// Сами файлы лежат в MinIO; в PostgreSQL — только метаданные и общая таблица <c>outbox</c>
/// (ADR-002, ADR-019). Публикация <c>AttachmentUploaded</c> идёт в транзакции подтверждения загрузки.
/// </remarks>
/// <param name="options">Параметры контекста.</param>
public sealed class FileStorageDbContext(DbContextOptions<FileStorageDbContext> options) : DbContext(options)
{
    /// <summary>Подтверждённые и отклонённые вложения.</summary>
    public DbSet<Attachment> Attachments => Set<Attachment>();

    /// <summary>Выданные сессии загрузки.</summary>
    public DbSet<UploadSession> UploadSessions => Set<UploadSession>();

    /// <summary>События, ожидающие публикации в Kafka.</summary>
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfiguration(new AttachmentConfiguration());
        modelBuilder.ApplyConfiguration(new UploadSessionConfiguration());
        modelBuilder.ApplyOutboxConfiguration();

        base.OnModelCreating(modelBuilder);
    }
}
