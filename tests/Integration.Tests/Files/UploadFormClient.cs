using System.Net.Http.Headers;
using FileStorageService.Application.Storage;

namespace Integration.Tests.Files;

/// <summary>
/// Отправляет presigned POST-форму в MinIO так, как это делает клиент.
/// </summary>
/// <remarks>
/// Поля политики идут до файла, файл — последним в поле <c>file</c>: этого требует S3/MinIO.
/// </remarks>
internal static class UploadFormClient
{
    /// <summary>Отправляет форму с файлом.</summary>
    /// <param name="target">Адрес и поля политики.</param>
    /// <param name="bytes">Содержимое файла.</param>
    /// <param name="contentType">MIME-тип файла.</param>
    /// <param name="fieldOverrides">Поля, которые нужно заменить (для проверки отказов).</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Ответ MinIO.</returns>
    public static async Task<HttpResponseMessage> PostAsync(
        UploadTarget target,
        byte[] bytes,
        string contentType,
        IReadOnlyDictionary<string, string>? fieldOverrides = null,
        CancellationToken cancellationToken = default)
    {
        using var form = new MultipartFormDataContent();

        foreach (var (name, value) in target.Fields)
        {
            var effectiveValue = fieldOverrides is not null && fieldOverrides.TryGetValue(name, out var overridden)
                ? overridden
                : value;

            form.Add(new StringContent(effectiveValue), name);
        }

        if (fieldOverrides is not null)
        {
            foreach (var (name, value) in fieldOverrides)
            {
                if (!target.Fields.ContainsKey(name))
                {
                    form.Add(new StringContent(value), name);
                }
            }
        }

        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", "photo.jpg");

        using var httpClient = new HttpClient();

        return await httpClient.PostAsync(target.Url, form, cancellationToken);
    }
}
