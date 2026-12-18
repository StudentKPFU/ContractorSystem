namespace FileStorageService.Api.Contracts;

/// <summary>
/// Запрос на временную ссылку для загрузки файла.
/// </summary>
/// <param name="Kind">Назначение: <c>ReportPhoto</c>, <c>ActPhoto</c>, <c>ActDocument</c>, <c>Other</c>.</param>
/// <param name="ContentType">MIME-тип файла: <c>image/jpeg</c>, <c>image/png</c>, <c>application/pdf</c>.</param>
/// <param name="SizeBytes">Размер файла в байтах.</param>
public sealed record CreateUploadRequest(string Kind, string ContentType, long SizeBytes);
