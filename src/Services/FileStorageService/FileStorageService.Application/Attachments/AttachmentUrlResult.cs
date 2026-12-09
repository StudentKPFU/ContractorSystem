namespace FileStorageService.Application.Attachments;

/// <summary>
/// Результат выдачи временной ссылки на просмотр вложения.
/// </summary>
/// <param name="AttachmentId">Идентификатор вложения.</param>
/// <param name="Url">Подписанный URL для GET-запроса напрямую в хранилище.</param>
/// <param name="ExpiresAt">Момент истечения ссылки.</param>
public sealed record AttachmentUrlResult(
    Guid AttachmentId,
    string Url,
    DateTimeOffset ExpiresAt);
