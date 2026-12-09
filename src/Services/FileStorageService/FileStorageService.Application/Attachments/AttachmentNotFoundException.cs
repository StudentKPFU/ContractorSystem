namespace FileStorageService.Application.Attachments;

/// <summary>
/// Вложение не найдено, недоступно или принадлежит другому пользователю.
/// </summary>
/// <remarks>
/// Отдельного «доступ запрещён» нет намеренно: снаружи не должно быть видно,
/// существует ли чужой файл.
/// </remarks>
/// <param name="attachmentId">Идентификатор вложения.</param>
public sealed class AttachmentNotFoundException(Guid attachmentId)
    : Exception($"Вложение '{attachmentId}' не найдено.");
