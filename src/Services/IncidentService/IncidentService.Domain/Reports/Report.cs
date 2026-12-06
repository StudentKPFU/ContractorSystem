namespace IncidentService.Domain.Reports;

/// <summary>
/// Обращение жителя: категория, описание, координаты и необязательные вложения.
/// </summary>
/// <remarks>
/// Обращение и инцидент создаются одной транзакцией, поэтому статус сразу
/// <see cref="ReportStatus.Validated"/>: отдельного шага валидации в MVP нет (BR-INC-02).
/// </remarks>
public sealed class Report
{
    /// <summary>Идентификатор обращения.</summary>
    public Guid Id { get; set; }

    /// <summary>Идентификатор жителя. В MVP — из заглушки <c>ICurrentUser</c>, позже из клейма токена.</summary>
    public Guid ResidentId { get; set; }

    /// <summary>Ключ идемпотентности запроса клиента. Уникален в паре с жителем.</summary>
    public Guid IdempotencyKey { get; set; }

    /// <summary>Канал поступления обращения.</summary>
    public ReportChannel Channel { get; set; }

    /// <summary>Код категории из справочника NSI.</summary>
    public string CategoryCode { get; set; } = string.Empty;

    /// <summary>Описание проблемы.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Адрес текстом, как его указал житель.</summary>
    public string? AddressText { get; set; }

    /// <summary>Широта.</summary>
    public double Latitude { get; set; }

    /// <summary>Долгота.</summary>
    public double Longitude { get; set; }

    /// <summary>Состояние обращения.</summary>
    public ReportStatus Status { get; set; }

    /// <summary>Причина отклонения. Заполняется, когда появится отклонение обращений.</summary>
    public string? RejectionReason { get; set; }

    /// <summary>Момент создания обращения.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Момент валидации обращения.</summary>
    public DateTimeOffset? ValidatedAt { get; set; }

    /// <summary>Вложения обращения (идентификаторы файлов из File Storage).</summary>
    public List<ReportAttachment> Attachments { get; set; } = [];
}
