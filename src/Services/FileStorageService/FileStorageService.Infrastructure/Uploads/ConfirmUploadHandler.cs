using Contracts.Events;
using Contracts.Events.Attachment;
using Contracts.Messaging.Outbox;
using FileStorageService.Application.Abstractions;
using FileStorageService.Application.Options;
using FileStorageService.Application.Storage;
using FileStorageService.Application.Uploads;
using FileStorageService.Domain.Attachments;
using FileStorageService.Domain.Uploads;
using FileStorageService.Infrastructure.Persistence;
using FileStorageService.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FileStorageService.Infrastructure.Uploads;

/// <summary>
/// Подтверждает загрузку: проверяет объект в хранилище, создаёт вложение и ставит
/// <c>AttachmentUploaded</c> в Outbox одной транзакцией.
/// </summary>
/// <remarks>
/// Проверяются фактические размер и MIME-тип: presigned PUT их не ограничивает. При расхождении
/// объект удаляется, сессия остаётся действующей до истечения — клиент может загрузить файл заново.
/// Повторное подтверждение идемпотентно: возвращается уже созданное вложение без второго события.
/// </remarks>
/// <param name="dbContext">Контекст базы File Storage.</param>
/// <param name="objectStorage">Объектное хранилище.</param>
/// <param name="currentUser">Текущий пользователь из JWT.</param>
/// <param name="fileStorageOptions">Правила приёма файлов.</param>
/// <param name="minioOptions">Настройки бакета.</param>
/// <param name="outbox">Запись события в Outbox текущей транзакции.</param>
/// <param name="logger">Логгер.</param>
public sealed class ConfirmUploadHandler(
    FileStorageDbContext dbContext,
    IObjectStorage objectStorage,
    ICurrentUser currentUser,
    IOptions<FileStorageOptions> fileStorageOptions,
    IOptions<MinioOptions> minioOptions,
    IOutboxWriter outbox,
    ILogger<ConfirmUploadHandler> logger) : IConfirmUploadHandler
{
    /// <inheritdoc />
    public async Task<ConfirmUploadResult> HandleAsync(
        Guid uploadSessionId,
        CancellationToken cancellationToken)
    {
        var ownerId = currentUser.UserId;

        if (ownerId == Guid.Empty)
        {
            throw new UploadSessionNotFoundException(uploadSessionId);
        }

        var existing = await dbContext.Attachments
            .AsNoTracking()
            .SingleOrDefaultAsync(attachment => attachment.Id == uploadSessionId, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            if (existing.OwnerId != ownerId)
            {
                throw new UploadSessionNotFoundException(uploadSessionId);
            }

            return existing.Status == AttachmentStatus.Available
                ? ToResult(existing)
                : throw new UploadMismatchException("Вложение уже отклонено или удалено.");
        }

        var session = await dbContext.UploadSessions
            .SingleOrDefaultAsync(item => item.Id == uploadSessionId, cancellationToken)
            .ConfigureAwait(false);

        if (session is null || session.OwnerId != ownerId)
        {
            throw new UploadSessionNotFoundException(uploadSessionId);
        }

        var now = TruncateToMicroseconds(DateTimeOffset.UtcNow);

        switch (session.Status)
        {
            case UploadSessionStatus.Expired:
                throw new UploadSessionExpiredException(uploadSessionId);
            case UploadSessionStatus.Uploaded:
                throw new UploadMismatchException("Сессия уже подтверждена, но вложение не найдено.");
        }

        if (session.IsExpired(now))
        {
            session.MarkExpired(now);
            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            throw new UploadSessionExpiredException(uploadSessionId);
        }

        var stored = await objectStorage.StatAsync(session.ObjectKey, cancellationToken).ConfigureAwait(false)
            ?? throw new UploadNotCompletedException(uploadSessionId);

        var options = fileStorageOptions.Value;
        var contentType = NormalizeContentType(stored.ContentType);

        if (stored.SizeBytes != session.DeclaredSizeBytes)
        {
            await RejectObjectAsync(
                session,
                $"размер {stored.SizeBytes} не совпал с заявленным {session.DeclaredSizeBytes}",
                cancellationToken).ConfigureAwait(false);

            throw new UploadMismatchException(
                $"Размер загруженного файла не совпал с заявленным: {stored.SizeBytes} вместо {session.DeclaredSizeBytes}.");
        }

        if (stored.SizeBytes > options.MaxSizeBytes)
        {
            await RejectObjectAsync(session, "размер больше допустимого", cancellationToken).ConfigureAwait(false);

            throw new UploadMismatchException($"Размер файла больше допустимого: {options.MaxSizeBytes} байт.");
        }

        if (!string.Equals(contentType, session.DeclaredContentType, StringComparison.OrdinalIgnoreCase))
        {
            await RejectObjectAsync(
                session,
                $"тип '{contentType}' не совпал с заявленным '{session.DeclaredContentType}'",
                cancellationToken).ConfigureAwait(false);

            throw new UploadMismatchException(
                $"Тип загруженного файла не совпал с заявленным: '{contentType}' вместо '{session.DeclaredContentType}'.");
        }

        var checksum = await objectStorage.ComputeSha256Async(session.ObjectKey, cancellationToken)
            .ConfigureAwait(false);

        session.MarkUploaded(now);

        var attachment = Attachment.CreateAvailable(
            id: session.Id,
            ownerId: session.OwnerId,
            ownerTenantId: session.OwnerTenantId,
            kind: session.IntendedKind,
            bucket: minioOptions.Value.Bucket,
            objectKey: session.ObjectKey,
            contentType: contentType,
            sizeBytes: stored.SizeBytes,
            checksumSha256: checksum,
            createdAt: now);

        dbContext.Attachments.Add(attachment);

        var payload = new AttachmentUploadedV1
        {
            AttachmentId = attachment.Id,
            OwnerId = attachment.OwnerId,
            TenantId = null,
            ContentType = attachment.ContentType,
            SizeBytes = attachment.SizeBytes,
            UploadedAt = attachment.CreatedAt,
        };

        var envelope = EventEnvelope<AttachmentUploadedV1>.Create(
            payload,
            CorrelationContext.Current ?? Guid.CreateVersion7(),
            now) with
        {
            ActorId = attachment.OwnerId,
            ActorRole = currentUser.Roles.FirstOrDefault(),
        };

        outbox.Enqueue(envelope, AggregateTypes.Attachment, attachment.Id.ToString());

        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "Загрузка {UploadSessionId} подтверждена, вложение {AttachmentId} доступно.",
            session.Id,
            attachment.Id);

        return ToResult(attachment);
    }

    private async Task RejectObjectAsync(
        UploadSession session,
        string reason,
        CancellationToken cancellationToken)
    {
        try
        {
            await objectStorage.DeleteAsync(session.ObjectKey, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось удалить отклонённый объект {ObjectKey}.",
                session.ObjectKey);
        }

        logger.LogWarning("Загрузка {UploadSessionId} отклонена: {Reason}.", session.Id, reason);
    }

    private static string NormalizeContentType(string? contentType)
        => string.IsNullOrWhiteSpace(contentType)
            ? "application/octet-stream"
            : contentType.Trim().ToLowerInvariant();

    private static ConfirmUploadResult ToResult(Attachment attachment)
        => new(
            attachment.Id,
            attachment.Status.ToString(),
            attachment.ContentType,
            attachment.SizeBytes,
            attachment.ChecksumSha256,
            attachment.CreatedAt);

    private static DateTimeOffset TruncateToMicroseconds(DateTimeOffset value)
        => new(value.Ticks - (value.Ticks % 10), value.Offset);
}
