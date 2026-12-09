namespace FileStorageService.Application.Uploads;

/// <summary>
/// Запрос на выдачу временной ссылки для загрузки файла.
/// </summary>
/// <param name="Kind">Назначение вложения: <c>ReportPhoto</c>, <c>ActPhoto</c>, <c>ActDocument</c>, <c>Other</c>.</param>
/// <param name="ContentType">Заявленный MIME-тип файла.</param>
/// <param name="SizeBytes">Заявленный размер файла в байтах.</param>
public sealed record CreateUploadCommand(string Kind, string ContentType, long SizeBytes);
