namespace FileStorageService.Application.Uploads;

/// <summary>
/// Параметры загрузки не прошли проверку: тип, размер или назначение файла недопустимы.
/// </summary>
/// <param name="message">Что именно не подошло.</param>
public sealed class InvalidUploadRequestException(string message) : Exception(message);
