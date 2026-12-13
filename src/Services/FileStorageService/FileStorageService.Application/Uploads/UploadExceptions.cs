namespace FileStorageService.Application.Uploads;

/// <summary>
/// Сессия загрузки не найдена или принадлежит другому пользователю.
/// </summary>
/// <param name="uploadSessionId">Идентификатор сессии.</param>
public sealed class UploadSessionNotFoundException(Guid uploadSessionId)
    : Exception($"Сессия загрузки '{uploadSessionId}' не найдена.");

/// <summary>
/// Срок действия сессии загрузки истёк: ссылка больше не действует.
/// </summary>
/// <param name="uploadSessionId">Идентификатор сессии.</param>
public sealed class UploadSessionExpiredException(Guid uploadSessionId)
    : Exception($"Срок действия сессии загрузки '{uploadSessionId}' истёк.");

/// <summary>
/// Объект в хранилище отсутствует: клиент не загрузил файл по выданной ссылке.
/// </summary>
/// <param name="uploadSessionId">Идентификатор сессии.</param>
public sealed class UploadNotCompletedException(Guid uploadSessionId)
    : Exception($"Файл для сессии '{uploadSessionId}' не загружен.");

/// <summary>
/// Фактические параметры объекта не совпали с заявленными при выдаче ссылки.
/// </summary>
/// <param name="message">Что именно не совпало.</param>
public sealed class UploadMismatchException(string message) : Exception(message);
