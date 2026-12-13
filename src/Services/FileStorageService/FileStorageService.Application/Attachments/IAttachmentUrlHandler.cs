namespace FileStorageService.Application.Attachments;

/// <summary>
/// Выдаёт временную ссылку на просмотр вложения с проверкой прав.
/// </summary>
public interface IAttachmentUrlHandler
{
    /// <summary>Создаёт подписанный URL на чтение.</summary>
    /// <param name="attachmentId">Идентификатор вложения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Ссылка и момент её истечения.</returns>
    /// <exception cref="AttachmentNotFoundException">
    /// Вложение не найдено, не доступно или принадлежит другому пользователю.
    /// </exception>
    Task<AttachmentUrlResult> HandleAsync(Guid attachmentId, CancellationToken cancellationToken);
}
