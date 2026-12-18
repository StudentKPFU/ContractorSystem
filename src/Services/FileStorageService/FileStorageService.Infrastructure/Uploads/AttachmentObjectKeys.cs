namespace FileStorageService.Infrastructure.Uploads;

/// <summary>
/// Формирует ключ объекта в бакете.
/// </summary>
/// <remarks>
/// Ключ строится из идентификаторов, а не из клиентского имени файла: имя может содержать
/// разделители пути или подменённое расширение. Расширение берётся из проверенного MIME-типа.
/// </remarks>
internal static class AttachmentObjectKeys
{
    /// <summary>Ключ вида <c>{ownerId}/{attachmentId}.ext</c>.</summary>
    /// <param name="ownerId">Владелец файла.</param>
    /// <param name="attachmentId">Идентификатор вложения (он же идентификатор сессии).</param>
    /// <param name="contentType">Проверенный MIME-тип.</param>
    /// <returns>Ключ объекта.</returns>
    public static string Create(Guid ownerId, Guid attachmentId, string contentType)
        => $"{ownerId:D}/{attachmentId:D}{Extension(contentType)}";

    private static string Extension(string contentType)
        => contentType switch
        {
            "image/jpeg" => ".jpg",
            "image/png" => ".png",
            "application/pdf" => ".pdf",
            _ => ".bin",
        };
}
