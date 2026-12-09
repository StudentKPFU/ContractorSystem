namespace FileStorageService.Application.Storage;

/// <summary>
/// Параметры presigned POST для загрузки файла в объектное хранилище.
/// </summary>
/// <remarks>
/// Клиент отправляет multipart/form-data на <paramref name="Url"/>: сначала все поля
/// <paramref name="Fields"/>, последним — файл в поле <c>file</c>. Политика фиксирует ключ,
/// MIME-тип, срок и диапазон размера, поэтому обойти ограничения клиент не может.
/// </remarks>
/// <param name="Url">Адрес бакета для POST-формы.</param>
/// <param name="Fields">Поля формы с политикой и подписью.</param>
public sealed record UploadTarget(Uri Url, IReadOnlyDictionary<string, string> Fields);
