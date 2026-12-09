using FileStorageService.Application.Abstractions;
using FileStorageService.Application.Attachments;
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
/// Выдаёт разрешение на загрузку: проверяет параметры и квоту, создаёт сессию и presigned POST-политику.
/// </summary>
/// <remarks>
/// Байты через сервис не проходят: клиент отправляет multipart-форму напрямую в MinIO.
/// Политика фиксирует ключ, MIME-тип, срок и точный размер — превысить лимит или подменить файл
/// большего размера нельзя. Квоты применяются только к жителям: сотрудники загружают фото и акты
/// к отчётам и не ограничены.
/// </remarks>
/// <param name="dbContext">Контекст базы File Storage.</param>
/// <param name="objectStorage">Объектное хранилище.</param>
/// <param name="currentUser">Текущий пользователь из JWT.</param>
/// <param name="fileStorageOptions">Правила приёма файлов и квоты.</param>
/// <param name="minioOptions">Сроки действия ссылок.</param>
/// <param name="logger">Логгер.</param>
public sealed class CreateUploadHandler(
    FileStorageDbContext dbContext,
    IObjectStorage objectStorage,
    ICurrentUser currentUser,
    IOptions<FileStorageOptions> fileStorageOptions,
    IOptions<MinioOptions> minioOptions,
    ILogger<CreateUploadHandler> logger) : ICreateUploadHandler
{
    /// <inheritdoc />
    public async Task<CreateUploadResult> HandleAsync(
        CreateUploadCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var options = fileStorageOptions.Value;
        var ownerId = currentUser.UserId;

        if (ownerId == Guid.Empty)
        {
            throw new InvalidUploadRequestException("Не удалось определить пользователя по токену.");
        }

        var kind = ParseKind(command.Kind);
        var contentType = NormalizeContentType(command.ContentType, options);
        ValidateSize(command.SizeBytes, options.MaxSizeBytes);

        if (!AttachmentAccessPolicy.IsStaff(currentUser))
        {
            await EnsureQuotaAsync(ownerId, command.SizeBytes, options, cancellationToken).ConfigureAwait(false);
        }

        var sessionId = Guid.CreateVersion7();
        var objectKey = AttachmentObjectKeys.Create(ownerId, sessionId, contentType);
        var issuedAt = TruncateToMicroseconds(DateTimeOffset.UtcNow);
        var lifetime = minioOptions.Value.UploadPolicyLifetime;

        var session = UploadSession.Create(
            id: sessionId,
            ownerId: ownerId,
            ownerTenantId: null,
            intendedKind: kind,
            declaredContentType: contentType,
            declaredSizeBytes: command.SizeBytes,
            objectKey: objectKey,
            issuedAt: issuedAt,
            lifetime: lifetime);

        // Политика подписывается до сохранения: если хранилище недоступно, сессия не остаётся
        // в базе висящей. Сама форма без записи в базе бесполезна — подтвердить её нельзя.
        var upload = await objectStorage.CreateUploadTargetAsync(
                objectKey,
                contentType,
                command.SizeBytes,
                lifetime,
                cancellationToken)
            .ConfigureAwait(false);

        dbContext.UploadSessions.Add(session);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "Выдана сессия загрузки {UploadSessionId} для пользователя {OwnerId}.",
            sessionId,
            ownerId);

        return new CreateUploadResult(sessionId, upload, session.ExpiresAt, options.MaxSizeBytes);
    }

    private async Task EnsureQuotaAsync(
        Guid ownerId,
        long requestedBytes,
        FileStorageOptions options,
        CancellationToken cancellationToken)
    {
        var activeSessions = await dbContext.UploadSessions
            .CountAsync(
                session => session.OwnerId == ownerId && session.Status == UploadSessionStatus.Issued,
                cancellationToken)
            .ConfigureAwait(false);

        if (activeSessions >= options.MaxActiveUploadSessionsPerUser)
        {
            throw new UploadQuotaExceededException(
                $"У пользователя уже {activeSessions} активных загрузок, максимум {options.MaxActiveUploadSessionsPerUser}.");
        }

        var storedBytes = await dbContext.Attachments
            .Where(attachment => attachment.OwnerId == ownerId && attachment.Status == AttachmentStatus.Available)
            .SumAsync(attachment => (long?)attachment.SizeBytes, cancellationToken)
            .ConfigureAwait(false) ?? 0;

        if (storedBytes + requestedBytes > options.MaxStoredBytesPerUser)
        {
            throw new UploadQuotaExceededException(
                $"Подтверждённые вложения занимают {storedBytes} байт, лимит {options.MaxStoredBytesPerUser} байт.");
        }
    }

    private static AttachmentKind ParseKind(string kind)
    {
        return !Enum.TryParse<AttachmentKind>(kind, ignoreCase: true, out var parsed) ?
            throw new InvalidUploadRequestException($"Неизвестное назначение вложения: '{kind}'.") :
            parsed;
    }

    private static string NormalizeContentType(string contentType, FileStorageOptions options)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            throw new InvalidUploadRequestException("Не задан MIME-тип файла.");
        }

        var normalized = contentType.Trim().ToLowerInvariant();

        if (!options.AllowedContentTypes.Contains(normalized, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidUploadRequestException($"Тип файла '{contentType}' не разрешён.");
        }

        return normalized;
    }

    private static void ValidateSize(long sizeBytes, long maxSizeBytes)
    {
        if (sizeBytes <= 0)
        {
            throw new InvalidUploadRequestException("Размер файла должен быть положительным.");
        }

        if (sizeBytes > maxSizeBytes)
        {
            throw new InvalidUploadRequestException(
                $"Размер файла больше допустимого: {maxSizeBytes} байт.");
        }
    }

    private static DateTimeOffset TruncateToMicroseconds(DateTimeOffset value)
        => new(value.Ticks - (value.Ticks % 10), value.Offset);
}
