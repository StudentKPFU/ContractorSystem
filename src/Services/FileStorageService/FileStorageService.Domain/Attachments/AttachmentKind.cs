namespace FileStorageService.Domain.Attachments;

/// <summary>Назначение вложения.</summary>
public enum AttachmentKind
{
    /// <summary>Фотография к обращению жителя.</summary>
    ReportPhoto,

    /// <summary>Фотография к отчёту о выполнении.</summary>
    ActPhoto,

    /// <summary>Документ (акт) к отчёту о выполнении.</summary>
    ActDocument,

    /// <summary>Прочее вложение.</summary>
    Other,
}
