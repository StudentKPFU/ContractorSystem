namespace FileStorageService.Application.Storage;

/// <summary>
/// Доступ к объектному хранилищу: временные ссылки и проверка объектов.
/// </summary>
/// <remarks>
/// Сервис не перекладывает байты файлов через себя: клиент загружает и скачивает напрямую по
/// подписанной ссылке, а сервис выдаёт разрешение и проверяет результат загрузки.
/// </remarks>
public interface IObjectStorage
{
    /// <summary>
    /// Создаёт presigned POST-политику на загрузку объекта.
    /// </summary>
    /// <param name="objectKey">Ключ объекта.</param>
    /// <param name="contentType">MIME-тип, который должна подтвердить политика.</param>
    /// <param name="sizeBytes">Точный размер файла; политика разрешит только его.</param>
    /// <param name="lifetime">Срок действия политики.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Адрес формы и поля с подписью.</returns>
    Task<UploadTarget> CreateUploadTargetAsync(
        string objectKey,
        string contentType,
        long sizeBytes,
        TimeSpan lifetime,
        CancellationToken cancellationToken);

    /// <summary>Создаёт временную ссылку на чтение объекта методом GET.</summary>
    /// <param name="objectKey">Ключ объекта.</param>
    /// <param name="lifetime">Срок действия ссылки.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Подписанный URL.</returns>
    Task<string> CreateViewUrlAsync(string objectKey, TimeSpan lifetime, CancellationToken cancellationToken);

    /// <summary>Возвращает метаданные объекта или <c>null</c>, если объекта нет.</summary>
    /// <param name="objectKey">Ключ объекта.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Метаданные объекта или <c>null</c>.</returns>
    Task<StoredObject?> StatAsync(string objectKey, CancellationToken cancellationToken);

    /// <summary>Удаляет объект; отсутствие объекта не считается ошибкой.</summary>
    /// <param name="objectKey">Ключ объекта.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Задача удаления.</returns>
    Task DeleteAsync(string objectKey, CancellationToken cancellationToken);

    /// <summary>Считает SHA-256 содержимого объекта в нижнем регистре hex.</summary>
    /// <param name="objectKey">Ключ объекта.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Контрольная сумма.</returns>
    Task<string> ComputeSha256Async(string objectKey, CancellationToken cancellationToken);
}

/// <summary>Метаданные объекта в хранилище.</summary>
/// <param name="ContentType">MIME-тип, с которым объект сохранён.</param>
/// <param name="SizeBytes">Размер объекта в байтах.</param>
/// <param name="ETag">ETag, который вернуло хранилище.</param>
public sealed record StoredObject(string ContentType, long SizeBytes, string ETag);
