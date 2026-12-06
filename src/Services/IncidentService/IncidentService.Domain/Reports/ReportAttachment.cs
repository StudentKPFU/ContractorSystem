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
    private ReportAttachment()
    {
        // Для EF Core: материализация сущности из БД.
    }

    /// <summary>Идентификатор обращения.</summary>
    public Guid ReportId { get; private set; }

    /// <summary>Идентификатор файла из File Storage.</summary>
    public Guid AttachmentId { get; private set; }

    /// <summary>Момент привязки файла.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Создаёт ссылку на файл. Добавляется только через <see cref="Report.Create"/>.</summary>
    internal static ReportAttachment Create(Guid reportId, Guid attachmentId, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(attachmentId, Guid.Empty);

        return new ReportAttachment
        {
            ReportId = reportId,
            AttachmentId = attachmentId,
            CreatedAt = now,
        };
    }
}
