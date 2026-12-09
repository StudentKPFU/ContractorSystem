namespace IncidentService.Domain.Reports;

/// <summary>
/// Обращение жителя: категория, описание, координаты и необязательные вложения.
/// </summary>
/// <remarks>
/// Создаётся только через <see cref="Create"/>: так нельзя собрать обращение в недопустимом
/// состоянии. Обращение и инцидент создаются одной транзакцией, поэтому статус сразу
/// <see cref="ReportStatus.Validated"/> — отдельного шага валидации в MVP нет (BR-INC-02, STUB-10).
/// </remarks>
public sealed class Report
{
    private Report()
    {
        // Для EF Core: материализация сущности из БД.
    }

    /// <summary>Идентификатор обращения.</summary>
    public Guid Id { get; private set; }

    /// <summary>Идентификатор жителя. В MVP — из заглушки <c>ICurrentUser</c>, позже из клейма токена.</summary>
    public Guid ResidentId { get; private set; }

    /// <summary>Ключ идемпотентности запроса клиента. Уникален в паре с жителем.</summary>
    public Guid IdempotencyKey { get; private set; }

    /// <summary>Канал поступления обращения.</summary>
    public ReportChannel Channel { get; private set; }

    /// <summary>Код категории из справочника NSI.</summary>
    public string CategoryCode { get; private set; } = string.Empty;

    /// <summary>Описание проблемы.</summary>
    public string Description { get; private set; } = string.Empty;

    /// <summary>Адрес текстом, как его указал житель.</summary>
    public string? AddressText { get; private set; }

    /// <summary>Вид объекта, который выбрал житель (подсказка маршрутизатору).</summary>
    public string? AssetKindCode { get; private set; }

    /// <summary>Широта.</summary>
    public double Latitude { get; private set; }

    /// <summary>Долгота.</summary>
    public double Longitude { get; private set; }

    /// <summary>Состояние обращения.</summary>
    public ReportStatus Status { get; private set; }

    /// <summary>Причина отклонения. Заполняется, когда появится отклонение обращений.</summary>
    public string? RejectionReason { get; private set; }

    /// <summary>Момент создания обращения.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Момент валидации обращения.</summary>
    public DateTimeOffset? ValidatedAt { get; private set; }

    /// <summary>Вложения обращения (идентификаторы файлов из File Storage).</summary>
    public List<ReportAttachment> Attachments { get; private set; } = [];

    /// <summary>
    /// Регистрирует новое обращение в статусе <see cref="ReportStatus.Validated"/>.
    /// </summary>
    /// <param name="residentId">Житель, создающий обращение.</param>
    /// <param name="idempotencyKey">Ключ идемпотентности запроса клиента.</param>
    /// <param name="channel">Канал поступления.</param>
    /// <param name="categoryCode">Код категории из справочника NSI.</param>
    /// <param name="description">Описание проблемы.</param>
    /// <param name="addressText">Адрес текстом, необязателен.</param>
    /// <param name="latitude">Широта.</param>
    /// <param name="longitude">Долгота.</param>
    /// <param name="attachmentIds">Идентификаторы файлов из File Storage.</param>
    /// <param name="now">Момент регистрации; обрезан до микросекунд вызывающей стороной.</param>
    /// <param name="assetKindCode">Вид объекта, выбранный жителем; необязателен.</param>
    /// <returns>Новое обращение вместе с вложениями.</returns>
    /// <exception cref="ArgumentException">Нарушен инвариант обращения.</exception>
    public static Report Create(
        Guid residentId,
        Guid idempotencyKey,
        ReportChannel channel,
        string categoryCode,
        string description,
        string? addressText,
        double latitude,
        double longitude,
        IReadOnlyList<Guid> attachmentIds,
        DateTimeOffset now,
        string? assetKindCode = null)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(residentId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(idempotencyKey, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentOutOfRangeException.ThrowIfLessThan(latitude, -90d);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(latitude, 90d);
        ArgumentOutOfRangeException.ThrowIfLessThan(longitude, -180d);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(longitude, 180d);

        var report = new Report
        {
            Id = Guid.CreateVersion7(),
            ResidentId = residentId,
            IdempotencyKey = idempotencyKey,
            Channel = channel,
            CategoryCode = categoryCode,
            Description = description,
            AddressText = addressText,
            AssetKindCode = assetKindCode,
            Latitude = latitude,
            Longitude = longitude,
            Status = ReportStatus.Validated,
            CreatedAt = now,
            ValidatedAt = now,
        };

        foreach (var attachmentId in attachmentIds)
        {
            report.Attachments.Add(ReportAttachment.Create(report.Id, attachmentId, now));
        }

        return report;
    }
}
