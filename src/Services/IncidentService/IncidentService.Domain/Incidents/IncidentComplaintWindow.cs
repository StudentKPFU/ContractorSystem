namespace IncidentService.Domain.Incidents;

/// <summary>
/// Период после закрытия наряда, в течение которого житель может подтвердить устранение
/// или заявить претензию.
/// </summary>
public sealed class IncidentComplaintWindow
{
    /// <summary>Длительность окна в сутках.</summary>
    public const int ValidityDays = 7;

    private IncidentComplaintWindow()
    {
        // Для EF Core: материализация сущности из БД.
    }

    /// <summary>Идентификатор окна.</summary>
    public Guid Id { get; private set; }

    /// <summary>Инцидент, к которому относится окно.</summary>
    public Guid IncidentId { get; private set; }

    /// <summary>Наряд, закрытие которого открыло окно.</summary>
    public Guid SourceWorkOrderId { get; private set; }

    /// <summary>Момент открытия окна — момент закрытия исходного наряда.</summary>
    public DateTimeOffset OpenedAt { get; private set; }

    /// <summary>Момент истечения окна.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>Текущее состояние окна.</summary>
    public ComplaintWindowStatus Status { get; private set; }

    /// <summary>Момент закрытия окна решением жителя или по таймауту.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>Открывает окно на семь суток с момента закрытия наряда.</summary>
    /// <param name="incidentId">Инцидент.</param>
    /// <param name="sourceWorkOrderId">Закрытый наряд, запустивший окно.</param>
    /// <param name="openedAt">Момент закрытия наряда.</param>
    /// <returns>Новое открытое окно.</returns>
    public static IncidentComplaintWindow Open(
        Guid incidentId,
        Guid sourceWorkOrderId,
        DateTimeOffset openedAt)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(incidentId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(sourceWorkOrderId, Guid.Empty);

        return new IncidentComplaintWindow
        {
            Id = Guid.CreateVersion7(),
            IncidentId = incidentId,
            SourceWorkOrderId = sourceWorkOrderId,
            OpenedAt = openedAt,
            ExpiresAt = openedAt.AddDays(ValidityDays),
            Status = ComplaintWindowStatus.Open,
        };
    }

    /// <summary>Закрывает окно подтверждением жителя.</summary>
    /// <param name="at">Момент подтверждения.</param>
    public void Confirm(DateTimeOffset at)
    {
        CloseByDecision(ComplaintWindowStatus.Confirmed, at);
    }

    /// <summary>Закрывает окно претензией жителя.</summary>
    /// <param name="at">Момент претензии.</param>
    public void Reject(DateTimeOffset at)
    {
        CloseByDecision(ComplaintWindowStatus.Rejected, at);
    }

    /// <summary>
    /// Закрывает истёкшее окно. Возвращает <c>false</c>, если окно уже закрыто
    /// или срок ещё не наступил.
    /// </summary>
    /// <param name="at">Момент работы сканера.</param>
    /// <returns><c>true</c>, если окно переведено в <see cref="ComplaintWindowStatus.Expired"/>.</returns>
    public bool Expire(DateTimeOffset at)
    {
        if (Status != ComplaintWindowStatus.Open || at < ExpiresAt)
        {
            return false;
        }

        Status = ComplaintWindowStatus.Expired;
        ClosedAt = at;
        return true;
    }

    private void CloseByDecision(ComplaintWindowStatus status, DateTimeOffset at)
    {
        if (Status != ComplaintWindowStatus.Open)
        {
            throw new InvalidOperationException($"Окно подтверждения уже закрыто в состоянии {Status}.");
        }

        if (at >= ExpiresAt)
        {
            throw new InvalidOperationException("Срок окна подтверждения истёк.");
        }

        if (at < OpenedAt)
        {
            throw new ArgumentOutOfRangeException(
                nameof(at),
                at,
                "Момент решения не может быть раньше открытия окна.");
        }

        Status = status;
        ClosedAt = at;
    }
}
