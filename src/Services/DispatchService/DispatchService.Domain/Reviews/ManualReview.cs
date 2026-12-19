namespace DispatchService.Domain.Reviews;

/// <summary>
/// Запись ручного разбора наряда мэрией.
/// </summary>
/// <remarks>
/// Существует независимо от статуса наряда: при споре жителя наряд уже может быть закрыт
/// исходным выполнением или находиться на рассмотрении. Один наряд может последовательно
/// проходить несколько разборов.
/// </remarks>
public sealed class ManualReview
{
    private const int MaxReasonLength = 2000;

    private ManualReview()
    {
        // Для EF Core: материализация сущности из БД.
    }

    /// <summary>Идентификатор разбора.</summary>
    public Guid Id { get; private set; }

    /// <summary>Наряд, состояние которого рассматривает мэрия.</summary>
    public Guid WorkOrderId { get; private set; }

    /// <summary>Основной предмет разбора.</summary>
    public Guid IncidentId { get; private set; }

    /// <summary>Вид разбора.</summary>
    public ManualReviewKind Kind { get; private set; }

    /// <summary>Текущее состояние разбора.</summary>
    public ManualReviewStatus Status { get; private set; }

    /// <summary>Причина открытия разбора.</summary>
    public string Reason { get; private set; } = string.Empty;

    /// <summary>Комментарий жителя для спора по претензии.</summary>
    public string? ResidentComment { get; private set; }

    /// <summary>Решение мэрии после завершения разбора.</summary>
    public ManualReviewDecision? Decision { get; private set; }

    /// <summary>Обоснование решения мэрии.</summary>
    public string? DecisionReason { get; private set; }

    /// <summary>Выбранная организация при переназначении.</summary>
    public Guid? NewContractorId { get; private set; }

    /// <summary>Наряд, в котором продолжается работа после решения.</summary>
    public Guid? ResultWorkOrderId { get; private set; }

    /// <summary>Момент открытия разбора.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Кто принял решение.</summary>
    public Guid? DecidedBy { get; private set; }

    /// <summary>Момент решения.</summary>
    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>Открывает ручной разбор.</summary>
    /// <param name="workOrderId">Рассматриваемый наряд.</param>
    /// <param name="incidentId">Основной инцидент.</param>
    /// <param name="kind">Вид разбора.</param>
    /// <param name="reason">Причина открытия.</param>
    /// <param name="residentComment">Комментарий жителя, необязателен.</param>
    /// <param name="now">Момент открытия.</param>
    /// <returns>Новый открытый разбор.</returns>
    public static ManualReview Open(
        Guid workOrderId,
        Guid incidentId,
        ManualReviewKind kind,
        string reason,
        string? residentComment,
        DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(workOrderId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(incidentId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        return new ManualReview
        {
            Id = Guid.CreateVersion7(),
            WorkOrderId = workOrderId,
            IncidentId = incidentId,
            Kind = kind,
            Status = ManualReviewStatus.Open,
            Reason = Normalize(reason, nameof(reason))!,
            ResidentComment = Normalize(residentComment, nameof(residentComment)),
            CreatedAt = now,
        };
    }

    /// <summary>Возвращает решения, допустимые для указанного вида разбора.</summary>
    /// <param name="kind">Вид разбора.</param>
    /// <returns>Допустимые решения в стабильном порядке.</returns>
    public static IReadOnlyList<ManualReviewDecision> AllowedDecisions(ManualReviewKind kind)
        => kind switch
        {
            ManualReviewKind.ContractorRejected or ManualReviewKind.Other =>
            [
                ManualReviewDecision.ReassignContractor,
                ManualReviewDecision.CancelIncident,
            ],
            ManualReviewKind.ResidentDispute =>
            [
                ManualReviewDecision.Rework,
                ManualReviewDecision.ReassignContractor,
                ManualReviewDecision.ConfirmCompletion,
                ManualReviewDecision.CancelIncident,
            ],
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный вид разбора."),
        };

    /// <summary>Фиксирует решение мэрии.</summary>
    /// <param name="decision">Выбранное решение.</param>
    /// <param name="reason">Обоснование решения.</param>
    /// <param name="newContractorId">Новая организация для переназначения.</param>
    /// <param name="resultWorkOrderId">Наряд, в котором продолжается работа.</param>
    /// <param name="decidedBy">Кто принял решение.</param>
    /// <param name="now">Момент решения.</param>
    public void Decide(
        ManualReviewDecision decision,
        string reason,
        Guid? newContractorId,
        Guid? resultWorkOrderId,
        Guid decidedBy,
        DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(decidedBy, Guid.Empty);

        if (Status == ManualReviewStatus.Decided)
        {
            throw new InvalidOperationException("Решение по ручному разбору уже принято.");
        }

        if (!AllowedDecisions(Kind).Contains(decision))
        {
            throw new InvalidOperationException(
                $"Решение {decision} недопустимо для разбора вида {Kind}.");
        }

        var normalizedReason = Normalize(reason, nameof(reason))
            ?? throw new ArgumentException("Обоснование решения обязательно.", nameof(reason));

        if (decision == ManualReviewDecision.ReassignContractor)
        {
            if (newContractorId is null || newContractorId == Guid.Empty)
            {
                throw new ArgumentException("Для переназначения нужна новая организация.", nameof(newContractorId));
            }

            if (resultWorkOrderId is null || resultWorkOrderId == Guid.Empty)
            {
                throw new ArgumentException("Для переназначения нужен новый наряд.", nameof(resultWorkOrderId));
            }
        }
        else if (newContractorId is not null)
        {
            throw new ArgumentException("Новая организация допустима только при переназначении.", nameof(newContractorId));
        }

        if (decision == ManualReviewDecision.Rework && resultWorkOrderId != WorkOrderId)
        {
            throw new ArgumentException("При доработке продолжается работа по тому же наряду.", nameof(resultWorkOrderId));
        }

        if (decision is ManualReviewDecision.ConfirmCompletion or ManualReviewDecision.CancelIncident
            && resultWorkOrderId is not null)
        {
            throw new ArgumentException("При закрытии наряд для продолжения не создаётся.", nameof(resultWorkOrderId));
        }

        Decision = decision;
        DecisionReason = normalizedReason;
        NewContractorId = newContractorId;
        ResultWorkOrderId = resultWorkOrderId;
        DecidedBy = decidedBy;
        DecidedAt = now;
        Status = ManualReviewStatus.Decided;
    }

    private static string? Normalize(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim();
        if (normalized.Length > MaxReasonLength)
        {
            throw new ArgumentException(
                $"Текст не должен превышать {MaxReasonLength} символов.",
                parameterName);
        }

        return normalized;
    }
}
