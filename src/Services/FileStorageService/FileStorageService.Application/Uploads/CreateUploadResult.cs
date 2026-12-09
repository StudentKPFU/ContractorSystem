namespace FileStorageService.Application.Uploads;

using FileStorageService.Application.Storage;

/// <summary>
/// Результат выдачи разрешения на загрузку.
/// </summary>
/// <param name="UploadSessionId">Идентификатор сессии; он же станет идентификатором вложения.</param>
/// <param name="Upload">Адрес POST-формы и поля с подписью.</param>
/// <param name="ExpiresAt">Момент истечения разрешения.</param>
/// <param name="MaxSizeBytes">Максимальный размер, который примет сервис при подтверждении.</param>
public sealed record CreateUploadResult(
    Guid UploadSessionId,
    UploadTarget Upload,
    DateTimeOffset ExpiresAt,
    long MaxSizeBytes);
