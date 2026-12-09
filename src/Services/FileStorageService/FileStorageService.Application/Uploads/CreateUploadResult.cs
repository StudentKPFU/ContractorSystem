namespace FileStorageService.Application.Uploads;

/// <summary>
/// Результат выдачи ссылки на загрузку.
/// </summary>
/// <param name="UploadSessionId">Идентификатор сессии; он же станет идентификатором вложения.</param>
/// <param name="UploadUrl">Подписанный URL для PUT-запроса напрямую в хранилище.</param>
/// <param name="ExpiresAt">Момент истечения ссылки.</param>
/// <param name="MaxSizeBytes">Максимальный размер, который примет сервис при подтверждении.</param>
public sealed record CreateUploadResult(
    Guid UploadSessionId,
    string UploadUrl,
    DateTimeOffset ExpiresAt,
    long MaxSizeBytes);
