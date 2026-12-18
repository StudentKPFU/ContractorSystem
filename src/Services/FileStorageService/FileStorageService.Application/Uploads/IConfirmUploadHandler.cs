namespace FileStorageService.Application.Uploads;

/// <summary>
/// Подтверждает загрузку: проверяет объект в хранилище и превращает сессию во вложение.
/// </summary>
public interface IConfirmUploadHandler
{
    /// <summary>Подтверждает загрузку по идентификатору сессии.</summary>
    /// <param name="uploadSessionId">Идентификатор сессии загрузки.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Параметры доступного вложения.</returns>
    /// <exception cref="UploadSessionNotFoundException">Сессия не найдена или принадлежит другому пользователю.</exception>
    /// <exception cref="UploadSessionExpiredException">Срок действия сессии истёк.</exception>
    /// <exception cref="UploadNotCompletedException">Объект в хранилище отсутствует.</exception>
    /// <exception cref="UploadMismatchException">Размер или тип файла не совпали с заявленными.</exception>
    Task<ConfirmUploadResult> HandleAsync(Guid uploadSessionId, CancellationToken cancellationToken);
}
