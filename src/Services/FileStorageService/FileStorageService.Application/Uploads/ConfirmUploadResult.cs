namespace FileStorageService.Application.Uploads;

/// <summary>
/// Результат подтверждения загрузки.
/// </summary>
/// <param name="AttachmentId">Идентификатор вложения.</param>
/// <param name="Status">Состояние вложения: <c>Available</c>.</param>
/// <param name="ContentType">Проверенный MIME-тип.</param>
/// <param name="SizeBytes">Фактический размер в байтах.</param>
/// <param name="ChecksumSha256">SHA-256 содержимого в нижнем регистре hex.</param>
/// <param name="UploadedAt">Момент подтверждения загрузки.</param>
public sealed record ConfirmUploadResult(
    Guid AttachmentId,
    string Status,
    string ContentType,
    long SizeBytes,
    string ChecksumSha256,
    DateTimeOffset UploadedAt);
