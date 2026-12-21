using IncidentService.Domain.Reports;

namespace IncidentService.Domain.Incidents;

/// <summary>
/// Зарегистрированный инцидент.
/// </summary>
/// <remarks>
/// Создаётся только из обращения методом <see cref="Register"/> и в статусе
/// <see cref="IncidentStatus.Registered"/>. О нарядах инцидент не знает: статусы приходят
/// событиями из Dispatch (ADR-006).
/// </remarks>
public sealed class Incident
{
    private Incident()
    {
        // Для EF Core: материализация сущности из БД.
    }

    /// <summary>Идентификатор инцидента.</summary>
    public Guid Id { get; private set; }

    /// <summary>Идентификатор обращения, из которого создан инцидент.</summary>
    public Guid ReportId { get; private set; }

    /// <summary>Код категории из справочника NSI.</summary>
    public string CategoryCode { get; private set; } = string.Empty;

    /// <summary>Объект инфраструктуры из NSI. В MVP не заполняется: объект определяет IoT, а не житель.</summary>
    public Guid? AssetId { get; private set; }

    /// <summary>Вид объекта, который выбрал житель: подсказка маршрутизатору, а не точная привязка.</summary>
    public string? AssetKindCode { get; private set; }

    /// <summary>Адрес текстом из обращения: справочно для исполнителя.</summary>
    public string? AddressText { get; private set; }

    /// <summary>Широта.</summary>
    public double Latitude { get; private set; }

    /// <summary>Долгота.</summary>
    public double Longitude { get; private set; }

    /// <summary>Состояние инцидента.</summary>
    public IncidentStatus Status { get; private set; }

    /// <summary>Помечает инцидент назначенным на наряд (событие из Dispatch).</summary>
    /// <param name="at">Момент назначения.</param>
    public void AssignToWorkOrder(DateTimeOffset at)
    {
        if (Status == IncidentStatus.Registered)
        {
            Status = IncidentStatus.Assigned;
        }

        UpdatedAt = at;
    }

    /// <summary>
    /// Результат работ принят диспетчером, инцидент ожидает решения жителя.
    /// </summary>
    /// <param name="resolvedAt">Момент принятия результата работ.</param>
    /// <exception cref="InvalidOperationException">Инцидент уже закрыт или отменён.</exception>
    public void MarkAwaitingResident(DateTimeOffset resolvedAt)
    {
        if (Status is IncidentStatus.Closed or IncidentStatus.Cancelled)
        {
            throw new InvalidOperationException(
                $"Нельзя открыть окно подтверждения у инцидента в состоянии {Status}.");
        }

        if (resolvedAt < RegisteredAt)
        {
            throw new ArgumentOutOfRangeException(
                nameof(resolvedAt),
                resolvedAt,
                "Момент принятия результата не может быть раньше регистрации инцидента.");
        }

        Status = IncidentStatus.AwaitingResident;
        ResolvedAt = resolvedAt;
        UpdatedAt = resolvedAt;
    }

    /// <summary>
    /// Подтверждает устранение и закрывает инцидент.
    /// </summary>
    /// <param name="at">Момент решения жителя.</param>
    /// <exception cref="InvalidOperationException">Инцидент не ожидает решения жителя.</exception>
    public void ConfirmByResident(DateTimeOffset at)
    {
        EnsureAwaitingResident(nameof(ConfirmByResident));

        Status = IncidentStatus.Closed;
        CloseReason = IncidentCloseReason.ResidentConfirmed;
        ClosedAt = at;
        UpdatedAt = at;
    }

    /// <summary>
    /// Фиксирует претензию жителя: инцидент остаётся открытым для нового наряда.
    /// </summary>
    /// <param name="at">Момент решения жителя.</param>
    /// <exception cref="InvalidOperationException">Инцидент не ожидает решения жителя.</exception>
    public void RejectByResident(DateTimeOffset at)
    {
        EnsureAwaitingResident(nameof(RejectByResident));

        Status = IncidentStatus.InProgress;
        UpdatedAt = at;
    }

    /// <summary>
    /// Закрывает инцидент по истечении окна подтверждения.
    /// </summary>
    /// <param name="at">Момент автозакрытия.</param>
    /// <exception cref="InvalidOperationException">Инцидент не ожидает решения жителя.</exception>
    public void CloseByTimeout(DateTimeOffset at)
    {
        EnsureAwaitingResident(nameof(CloseByTimeout));

        Status = IncidentStatus.Closed;
        CloseReason = IncidentCloseReason.AutoTimeout;
        ClosedAt = at;
        UpdatedAt = at;
    }

    /// <summary>Закрывает инцидент решением мэрии.</summary>
    /// <param name="at">Момент решения.</param>
    /// <param name="comment">Обоснование решения мэрии; показывается жителю в карточке обращения.</param>
    /// <exception cref="InvalidOperationException">
    /// Инцидент уже закрыт или ожидает решения жителя.
    /// </exception>
    /// <exception cref="ArgumentException">Комментарий длиннее 2000 символов.</exception>
    public void CloseByAdminDecision(DateTimeOffset at, string? comment = null)
    {
        if (Status is IncidentStatus.Closed or IncidentStatus.Cancelled)
        {
            throw new InvalidOperationException(
                $"Инцидент {Id} уже закрыт или отменён.");
        }

        if (Status == IncidentStatus.AwaitingResident)
        {
            throw new InvalidOperationException(
                $"Инцидент {Id} ожидает решения жителя и не может быть закрыт решением мэрии.");
        }

        var normalizedComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (normalizedComment is { Length: > 2000 })
        {
            throw new ArgumentException(
                "Обоснование решения мэрии не должно быть длиннее 2000 символов.",
                nameof(comment));
        }

        Status = IncidentStatus.Closed;
        CloseReason = IncidentCloseReason.AdminDecision;
        CloseComment = normalizedComment;
        ClosedAt = at;
        UpdatedAt = at;
    }

    /// <summary>Момент последнего изменения записи.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Причина закрытия.</summary>
    public IncidentCloseReason? CloseReason { get; private set; }

    /// <summary>Комментарий к причине закрытия; для <c>AdminDecision</c> — обоснование решения мэрии.</summary>
    public string? CloseComment { get; private set; }

    /// <summary>Момент регистрации.</summary>
    public DateTimeOffset RegisteredAt { get; private set; }

    /// <summary>Момент, когда результат работ проверен и принят.</summary>
    public DateTimeOffset? ResolvedAt { get; private set; }

    /// <summary>Момент закрытия.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>
    /// Регистрирует инцидент по обращению: копирует категорию и координаты.
    /// </summary>
    /// <param name="report">Обращение, из которого создаётся инцидент.</param>
    /// <param name="now">Момент регистрации.</param>
    /// <returns>Новый инцидент в статусе <see cref="IncidentStatus.Registered"/>.</returns>
    public static Incident Register(Report report, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(report);

        return new Incident
        {
            Id = Guid.CreateVersion7(),
            ReportId = report.Id,
            CategoryCode = report.CategoryCode,

            // STUB-04: объект из NSI не определяется, маршрутизация по объекту — Этап 2 (N-11).
            AssetId = null,
            AssetKindCode = report.AssetKindCode,
            AddressText = report.AddressText,
            Latitude = report.Latitude,
            Longitude = report.Longitude,
            Status = IncidentStatus.Registered,
            RegisteredAt = now,
            UpdatedAt = now,
        };
    }

    private void EnsureAwaitingResident(string operation)
    {
        if (Status != IncidentStatus.AwaitingResident)
        {
            throw new InvalidOperationException(
                $"Операция {operation} недоступна для инцидента в состоянии {Status}.");
        }
    }
}
