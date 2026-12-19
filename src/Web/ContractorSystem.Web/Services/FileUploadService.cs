using System.Net.Http.Headers;
using Microsoft.AspNetCore.Components.Forms;

namespace ContractorSystem.Web.Services;

/// <summary>
/// Загрузка вложений по трём шагам File Storage: сессия → presigned POST в MinIO → подтверждение.
/// </summary>
/// <param name="http">HTTP-клиент браузера (для прямой загрузки в MinIO).</param>
/// <param name="api">Клиент API шлюза.</param>
public sealed class FileUploadService(HttpClient http, ApiClient api)
{
    /// <summary>Максимальный размер файла, принимаемый сервисом (10 МБ).</summary>
    public const long MaxFileSizeBytes = 10 * 1024 * 1024;

    /// <summary>Разрешённые MIME-типы.</summary>
    public static readonly IReadOnlyList<string> AllowedContentTypes =
    [
        "image/jpeg",
        "image/png",
        "application/pdf",
    ];

    /// <summary>
    /// Загружает файл и возвращает идентификатор подтверждённого вложения.
    /// </summary>
    /// <param name="file">Выбранный в браузере файл.</param>
    /// <param name="kind">Назначение: <c>ReportPhoto</c>, <c>ActPhoto</c>, <c>ActDocument</c>, <c>Other</c>.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Идентификатор вложения.</returns>
    /// <exception cref="FileUploadException">Файл не прошёл проверку или не загрузился.</exception>
    /// <exception cref="ApiException">Сервис File Storage вернул ошибку.</exception>
    public async Task<Guid> UploadAsync(IBrowserFile file, string kind, CancellationToken cancellationToken = default)
    {
        var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType;

        if (!AllowedContentTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase))
        {
            throw new FileUploadException($"Недопустимый тип файла «{contentType}». Разрешены JPEG, PNG и PDF.");
        }

        if (file.Size <= 0 || file.Size > MaxFileSizeBytes)
        {
            throw new FileUploadException($"Размер файла должен быть не больше {MaxFileSizeBytes / (1024 * 1024)} МБ.");
        }

        var session = await api.PostAsync<CreateUploadRequest, CreateUploadResult>(
            "/api/files/api/v1/uploads",
            new CreateUploadRequest(kind, contentType, file.Size),
            cancellationToken: cancellationToken);

        await using var stream = file.OpenReadStream(MaxFileSizeBytes, cancellationToken);
        using var form = new MultipartFormDataContent();

        // Поля политики и подписи MinIO должны идти до файла: поле file закрывает multipart-форму.
        foreach (var (name, value) in session.Upload.Fields)
        {
            form.Add(new StringContent(value), name);
        }

        using var fileContent = new StreamContent(stream);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "file", file.Name);

        using var uploadResponse = await http.PostAsync(session.Upload.Url, form, cancellationToken);

        if (!uploadResponse.IsSuccessStatusCode)
        {
            throw new FileUploadException($"Не удалось загрузить файл в хранилище (HTTP {(int)uploadResponse.StatusCode}).");
        }

        var confirmed = await api.PostAsync<ConfirmUploadResult>(
            $"/api/files/api/v1/uploads/{session.UploadSessionId}/confirm",
            cancellationToken);

        return confirmed.AttachmentId;
    }

    /// <summary>
    /// Возвращает временную ссылку на просмотр вложения.
    /// </summary>
    /// <param name="attachmentId">Идентификатор вложения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Подписанный URL.</returns>
    public async Task<string> GetAttachmentUrlAsync(Guid attachmentId, CancellationToken cancellationToken = default)
    {
        var result = await api.GetAsync<AttachmentUrlResult>(
            $"/api/files/api/v1/attachments/{attachmentId}/url",
            cancellationToken);

        return result.Url;
    }
}

/// <summary>
/// Ошибка загрузки файла, понятная пользователю.
/// </summary>
/// <param name="message">Описание ошибки.</param>
public sealed class FileUploadException(string message) : Exception(message);
