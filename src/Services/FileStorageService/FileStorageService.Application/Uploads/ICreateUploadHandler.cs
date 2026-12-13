namespace FileStorageService.Application.Uploads;

/// <summary>
/// Выдаёт разрешение на загрузку файла по временной ссылке.
/// </summary>
public interface ICreateUploadHandler
{
    /// <summary>Создаёт сессию загрузки и возвращает подписанный URL.</summary>
    /// <param name="command">Заявленные параметры файла.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Идентификатор сессии и ссылка для загрузки.</returns>
    /// <exception cref="InvalidUploadRequestException">Параметры не прошли проверку.</exception>
    Task<CreateUploadResult> HandleAsync(CreateUploadCommand command, CancellationToken cancellationToken);
}
