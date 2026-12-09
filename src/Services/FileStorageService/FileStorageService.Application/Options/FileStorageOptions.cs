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

    /// <summary>Сколько активных сессий загрузки может быть у жителя одновременно.</summary>
    public int MaxActiveUploadSessionsPerUser { get; set; } = 10;

    /// <summary>Сколько байтов подтверждённых вложений может хранить один житель.</summary>
    public long MaxStoredBytesPerUser { get; set; } = 100L * 1024 * 1024;

    /// <summary>Интервал фоновой очистки незавершённых загрузок.</summary>
    public TimeSpan CleanupInterval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Пауза после истечения сессии перед удалением объекта.</summary>
    public TimeSpan CleanupGracePeriod { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Сколько сессий обрабатывать за один цикл очистки.</summary>
    public int CleanupBatchSize { get; set; } = 50;

    /// <summary>Разрешённые MIME-типы.</summary>
    public string[] AllowedContentTypes { get; set; } =
    [
        "image/jpeg",
        "image/png",
        "application/pdf",
    ];
}
