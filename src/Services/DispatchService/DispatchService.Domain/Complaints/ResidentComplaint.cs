namespace DispatchService.Domain.Complaints;

/// <summary>
/// Претензия жителя к результату работ по исходному наряду.
/// </summary>
/// <remarks>
/// Запись неизменяема: она хранит исходные данные решения жителя, пока Dispatch ищет
/// дубликат и создаёт новый наряд. Происхождение созданного наряда хранится в
/// <c>WorkOrder.SourceComplaintId</c>.
/// </remarks>
public sealed class ResidentComplaint
{
    private const int MaxCommentLength = 2000;

    private ResidentComplaint()
    {
        // Для EF Core: материализация сущности из БД.
    }

    /// <summary>Идентификатор претензии.</summary>
    public Guid Id { get; private set; }

    /// <summary>Исходный наряд, результат которого отклонён.</summary>
    public Guid SourceWorkOrderId { get; private set; }

    /// <summary>Спорный инцидент из Incident Service.</summary>
    public Guid IncidentId { get; private set; }

    /// <summary>Житель, заявивший претензию.</summary>
    public Guid ResidentId { get; private set; }

    /// <summary>Комментарий жителя.</summary>
    public string? Comment { get; private set; }

    /// <summary>Момент решения жителя.</summary>
    public DateTimeOffset DecidedAt { get; private set; }

    /// <summary>Момент получения претензии Dispatch.</summary>
    public DateTimeOffset ReceivedAt { get; private set; }

    /// <summary>Идентификатор входящего события — источник претензии.</summary>
    public Guid SourceEventId { get; private set; }

    /// <summary>Создаёт запись о претензии.</summary>
    /// <param name="sourceWorkOrderId">Исходный наряд.</param>
    /// <param name="incidentId">Спорный инцидент.</param>
    /// <param name="residentId">Житель.</param>
    /// <param name="comment">Комментарий жителя, необязателен.</param>
    /// <param name="decidedAt">Момент решения жителя.</param>
    /// <param name="receivedAt">Момент получения Dispatch.</param>
    /// <param name="sourceEventId">Идентификатор входящего события.</param>
    /// <returns>Новая претензия.</returns>
    /// <exception cref="ArgumentException">Нарушен инвариант претензии.</exception>
    public static ResidentComplaint Create(
        Guid sourceWorkOrderId,
        Guid incidentId,
        Guid residentId,
        string? comment,
        DateTimeOffset decidedAt,
        DateTimeOffset receivedAt,
        Guid sourceEventId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(sourceWorkOrderId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(incidentId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(residentId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(sourceEventId, Guid.Empty);

        var normalizedComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (normalizedComment is { Length: > MaxCommentLength })
        {
            throw new ArgumentException(
                $"Комментарий претензии не должен превышать {MaxCommentLength} символов.",
                nameof(comment));
        }

        return new ResidentComplaint
        {
            Id = Guid.CreateVersion7(),
            SourceWorkOrderId = sourceWorkOrderId,
            IncidentId = incidentId,
            ResidentId = residentId,
            Comment = normalizedComment,
            DecidedAt = decidedAt,
            ReceivedAt = receivedAt,
            SourceEventId = sourceEventId,
        };
    }
}
