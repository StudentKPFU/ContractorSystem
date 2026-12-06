namespace IncidentService.Domain.Reports;

/// <summary>
/// Ссылка обращения на файл в File Storage.
/// </summary>
/// <remarks>
/// Внешнего ключа на файлы нет: они живут в отдельной базе. Идентификатор проверяется
/// сервисом хранилища, а не здесь.
/// </remarks>
public sealed class ReportAttachment
{
    /// <summary>Идентификатор обращения.</summary>
    public Guid ReportId { get; set; }

    /// <summary>Идентификатор файла из File Storage.</summary>
    public Guid AttachmentId { get; set; }

    /// <summary>Момент привязки файла.</summary>
    public DateTimeOffset CreatedAt { get; set; }
}
