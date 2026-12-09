namespace FileStorageService.Application.Options;

/// <summary>
/// Правила приёма файлов.
/// </summary>
/// <remarks>
/// Ограничения проверяются до выдачи ссылки: клиент получает понятную ошибку, а не узнаёт
/// о превышении размера после загрузки. Фактический размер и тип всё равно проверяются
/// при подтверждении — presigned PUT не ограничивает тело запроса.
/// </remarks>
public sealed class FileStorageOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "FileStorage";

    /// <summary>Максимальный размер файла в байтах (по умолчанию 10 МБ).</summary>
    public long MaxSizeBytes { get; set; } = 10 * 1024 * 1024;

    /// <summary>Разрешённые MIME-типы.</summary>
    public string[] AllowedContentTypes { get; set; } =
    [
        "image/jpeg",
        "image/png",
        "application/pdf",
    ];
}
