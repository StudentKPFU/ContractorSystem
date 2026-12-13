using FileStorageService.Application.Abstractions;
using FileStorageService.Application.Attachments;
using FileStorageService.Application.Storage;
using FileStorageService.Domain.Attachments;
using FileStorageService.Infrastructure.Persistence;
using FileStorageService.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FileStorageService.Infrastructure.Attachments;

/// <summary>
/// Выдаёт временную ссылку на чтение вложения после проверки прав.
/// </summary>
/// <remarks>
/// Байты идут напрямую из MinIO: сервис только подписывает GET. Наружу не различаются
/// «нет файла» и «чужой файл» — в обоих случаях 404, чтобы нельзя было перебирать идентификаторы.
/// </remarks>
/// <param name="dbContext">Контекст базы File Storage.</param>
/// <param name="objectStorage">Объектное хранилище.</param>
/// <param name="currentUser">Текущий пользователь из JWT.</param>
/// <param name="minioOptions">Сроки действия ссылок.</param>
/// <param name="logger">Логгер.</param>
public sealed class GetAttachmentUrlHandler(
    FileStorageDbContext dbContext,
    IObjectStorage objectStorage,
    ICurrentUser currentUser,
    IOptions<MinioOptions> minioOptions,
    ILogger<GetAttachmentUrlHandler> logger) : IAttachmentUrlHandler
{
    /// <inheritdoc />
    public async Task<AttachmentUrlResult> HandleAsync(
        Guid attachmentId,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId == Guid.Empty)
        {
            throw new AttachmentNotFoundException(attachmentId);
        }

        var attachment = await dbContext.Attachments
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == attachmentId, cancellationToken)
            .ConfigureAwait(false);

        if (attachment is null
            || attachment.Status != AttachmentStatus.Available
            || !AttachmentAccessPolicy.CanView(attachment, currentUser))
        {
            throw new AttachmentNotFoundException(attachmentId);
        }

        var lifetime = minioOptions.Value.ViewUrlLifetime;
        var url = await objectStorage.CreateViewUrlAsync(attachment.ObjectKey, lifetime, cancellationToken)
            .ConfigureAwait(false);

        var expiresAt = TruncateToMicroseconds(DateTimeOffset.UtcNow) + lifetime;

        logger.LogInformation(
            "Выдана ссылка на просмотр вложения {AttachmentId} пользователю {UserId}.",
            attachmentId,
            currentUser.UserId);

        return new AttachmentUrlResult(attachment.Id, url, expiresAt);
    }

    private static DateTimeOffset TruncateToMicroseconds(DateTimeOffset value)
        => new(value.Ticks - (value.Ticks % 10), value.Offset);
}
