namespace IncidentService.Domain.Incidents;

/// <summary>Записанное решение жителя по окну подтверждения.</summary>
public sealed class ResidentDecision
{
    private ResidentDecision()
    {
        // Для EF Core: материализация сущности из БД.
    }

    /// <summary>Идентификатор решения.</summary>
    public Guid Id { get; private set; }

    /// <summary>Инцидент.</summary>
    public Guid IncidentId { get; private set; }

    /// <summary>Окно, в котором принято решение.</summary>
    public Guid ComplaintWindowId { get; private set; }

    /// <summary>Житель, принявший решение.</summary>
    public Guid ResidentId { get; private set; }

    /// <summary>Значение решения.</summary>
    public ResidentDecisionType Decision { get; private set; }

    /// <summary>Комментарий к претензии; для подтверждения не хранится.</summary>
    public string? Comment { get; private set; }

    /// <summary>Момент решения.</summary>
    public DateTimeOffset DecidedAt { get; private set; }

    /// <summary>Создаёт запись о решении жителя.</summary>
    /// <param name="window">Окно подтверждения.</param>
    /// <param name="residentId">Житель.</param>
    /// <param name="decision">Решение.</param>
    /// <param name="comment">Комментарий к претензии.</param>
    /// <param name="decidedAt">Момент решения.</param>
    /// <returns>Новая запись решения.</returns>
    /// <exception cref="ArgumentException">
    /// Для претензии не задан комментарий или превышена его длина; для подтверждения
    /// комментарий не принимается.
    /// </exception>
    public static ResidentDecision Record(
        IncidentComplaintWindow window,
        Guid residentId,
        ResidentDecisionType decision,
        string? comment,
        DateTimeOffset decidedAt)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentOutOfRangeException.ThrowIfEqual(residentId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(window.Id, Guid.Empty);

        if (decision == ResidentDecisionType.Rejected)
        {
            if (string.IsNullOrWhiteSpace(comment))
            {
                throw new ArgumentException("Для претензии нужно указать комментарий.", nameof(comment));
            }

            comment = comment.Trim();
            if (comment.Length > 2000)
            {
                throw new ArgumentException("Комментарий к претензии не может быть длиннее 2000 символов.", nameof(comment));
            }
        }
        else
        {
            comment = null;
        }

        return new ResidentDecision
        {
            Id = Guid.CreateVersion7(),
            IncidentId = window.IncidentId,
            ComplaintWindowId = window.Id,
            ResidentId = residentId,
            Decision = decision,
            Comment = comment,
            DecidedAt = decidedAt,
        };
    }
}
