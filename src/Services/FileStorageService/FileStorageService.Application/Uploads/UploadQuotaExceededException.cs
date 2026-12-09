namespace FileStorageService.Application.Uploads;

/// <summary>
/// Пользователь превысил квоту на загрузку вложений.
/// </summary>
/// <param name="message">Что именно превышено.</param>
public sealed class UploadQuotaExceededException(string message) : Exception(message);
