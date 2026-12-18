namespace FileStorageService.Infrastructure.Storage;

/// <summary>
/// Настройки объектного хранилища и временных ссылок.
/// </summary>
public sealed class MinioOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "Minio";

    /// <summary>Адрес S3-совместимого хранилища, например <c>localhost:9000</c>.</summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>Ключ доступа сервиса.</summary>
    public string AccessKey { get; set; } = string.Empty;

    /// <summary>Секретный ключ сервиса.</summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>Бакет для вложений.</summary>
    public string Bucket { get; set; } = "attachments";

    /// <summary>Использовать ли TLS при обращении к хранилищу.</summary>
    public bool UseSsl { get; set; }

    /// <summary>Срок действия ссылки на загрузку.</summary>
    public TimeSpan UploadPolicyLifetime { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>Срок действия ссылки на просмотр.</summary>
    public TimeSpan ViewUrlLifetime { get; set; } = TimeSpan.FromMinutes(5);
}
