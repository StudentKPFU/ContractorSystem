namespace DispatchService.Domain.WorkOrders;

/// <summary>
/// Зафиксированное нарушение SLA. Неизменяемый снапшот на момент обнаружения.
/// </summary>
/// <remarks>
/// На один интервал создаётся не более одного нарушения (ADR-011). Если пропущены оба
/// срока, фиксируется первое нарушение — реакции; срок устранения отдельно не проверяется.
/// </remarks>
public sealed class SlaViolation
{
    private SlaViolation()
    {
        // Для EF Core: материализация сущности из БД.
    }

    /// <summary>Идентификатор нарушения.</summary>
    public Guid Id { get; private set; }

    /// <summary>Интервал SLA, к которому относится нарушение.</summary>
    public Guid SlaIntervalId { get; private set; }

    /// <summary>Наряд интервала.</summary>
    public Guid WorkOrderId { get; private set; }

    /// <summary>Организация, ответственность которой снята нарушением.</summary>
    public Guid ContractorId { get; private set; }

    /// <summary>Тип нарушения.</summary>
    public SlaBreachType BreachType { get; private set; }

    /// <summary>Пропущенный срок SLA.</summary>
    public DateTimeOffset DeadlineAt { get; private set; }

    /// <summary>Момент обнаружения нарушения сканером.</summary>
    public DateTimeOffset DetectedAt { get; private set; }

    /// <summary>Целое число минут просрочки на момент обнаружения.</summary>
    public int OverdueMinutes { get; private set; }

    /// <summary>
    /// Проверяет, наступило ли нарушение интервала, и создаёт его снапшот.
    /// </summary>
    /// <param name="interval">Интервал SLA.</param>
    /// <param name="contractorId">Ответственная организация.</param>
    /// <param name="detectedAt">Момент обнаружения.</param>
    /// <returns>
    /// Созданное нарушение или <c>null</c>, если сроки ещё не пропущены либо интервал был
    /// остановлен до соответствующего срока.
    /// </returns>
    public static SlaViolation? TryDetect(
        SlaInterval interval,
        Guid contractorId,
        DateTimeOffset detectedAt)
    {
        ArgumentNullException.ThrowIfNull(interval);

        var reactionMetOnTime = interval.ReactionMetAt is { } reactionMetAt
            && reactionMetAt <= interval.ReactionDeadline;
        var reactionWasSkipped = interval.ReactionDeadline < detectedAt
            && (interval.StoppedAt is null || interval.StoppedAt > interval.ReactionDeadline);

        if (!reactionMetOnTime && reactionWasSkipped)
        {
            return Create(
                interval,
                contractorId,
                SlaBreachType.Reaction,
                interval.ReactionDeadline,
                detectedAt);
        }

        var resolutionWasSkipped = interval.ResolutionDeadline < detectedAt
            && (interval.StoppedAt is null || interval.StoppedAt > interval.ResolutionDeadline);

        if (reactionMetOnTime && resolutionWasSkipped)
        {
            return Create(
                interval,
                contractorId,
                SlaBreachType.Resolution,
                interval.ResolutionDeadline,
                detectedAt);
        }

        return null;
    }

    private static SlaViolation Create(
        SlaInterval interval,
        Guid contractorId,
        SlaBreachType breachType,
        DateTimeOffset deadlineAt,
        DateTimeOffset detectedAt)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(contractorId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfLessThan(detectedAt, deadlineAt);

        var overdueMinutes = checked((int)Math.Floor((detectedAt - deadlineAt).TotalMinutes));

        return new SlaViolation
        {
            Id = Guid.CreateVersion7(),
            SlaIntervalId = interval.Id,
            WorkOrderId = interval.WorkOrderId,
            ContractorId = contractorId,
            BreachType = breachType,
            DeadlineAt = deadlineAt,
            DetectedAt = detectedAt,
            OverdueMinutes = overdueMinutes,
        };
    }
}
