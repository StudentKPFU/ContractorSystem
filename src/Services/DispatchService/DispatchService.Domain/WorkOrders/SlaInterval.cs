namespace DispatchService.Domain.WorkOrders;

/// <summary>
/// Интервал SLA наряда: сроки реакции и устранения и причина его остановки.
/// </summary>
/// <remarks>
/// Интервал — снимок выбранного норматива. Он не ссылается внешним ключом на проекцию
/// NSI: проекция заменяется целиком, а интервал должен оставаться воспроизводимым.
/// </remarks>
public sealed class SlaInterval
{
    private SlaInterval()
    {
        // Для EF Core: материализация сущности из БД.
    }

    /// <summary>Идентификатор интервала.</summary>
    public Guid Id { get; private set; }

    /// <summary>Идентификатор наряда.</summary>
    public Guid WorkOrderId { get; private set; }

    /// <summary>Номер интервала в рамках наряда, начиная с 1.</summary>
    public int IntervalIndex { get; private set; }

    /// <summary>Идентификатор норматива NSI, по которому рассчитаны сроки.</summary>
    public Guid SlaRuleId { get; private set; }

    /// <summary>Приоритет, по которому выбран норматив.</summary>
    public string Priority { get; private set; } = string.Empty;

    /// <summary>Событие, создавшее интервал; мягкая ссылка без внешнего ключа.</summary>
    public Guid TriggerEventId { get; private set; }

    /// <summary>Момент запуска интервала.</summary>
    public DateTimeOffset StartedAt { get; private set; }

    /// <summary>Срок реакции.</summary>
    public DateTimeOffset ReactionDeadline { get; private set; }

    /// <summary>Срок устранения.</summary>
    public DateTimeOffset ResolutionDeadline { get; private set; }

    /// <summary>Момент остановки; <c>null</c> для активного интервала.</summary>
    public DateTimeOffset? StoppedAt { get; private set; }

    /// <summary>Причина остановки; <c>null</c> для активного интервала.</summary>
    public SlaStopReason? StopReason { get; private set; }

    /// <summary>Момент принятия наряда организацией; <c>null</c>, пока реакция не выполнена.</summary>
    public DateTimeOffset? ReactionMetAt { get; private set; }

    /// <summary>Признак того, что интервал ещё активен.</summary>
    public bool IsActive => StoppedAt is null;

    /// <summary>
    /// Запускает интервал SLA по выбранному нормативу.
    /// </summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="intervalIndex">Номер интервала в рамках наряда.</param>
    /// <param name="plan">Параметры выбранного норматива.</param>
    /// <param name="triggerEventId">Событие, создавшее интервал.</param>
    /// <param name="startedAt">Момент запуска.</param>
    /// <returns>Новый активный интервал.</returns>
    /// <exception cref="ArgumentException">Нарушен инвариант интервала.</exception>
    public static SlaInterval Start(
        Guid workOrderId,
        int intervalIndex,
        SlaPlan plan,
        Guid triggerEventId,
        DateTimeOffset startedAt)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(workOrderId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfLessThan(intervalIndex, 1);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentOutOfRangeException.ThrowIfEqual(plan.SlaRuleId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(plan.Priority);
        ArgumentOutOfRangeException.ThrowIfEqual(triggerEventId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfLessThan(plan.ReactionMinutes, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(plan.ResolutionMinutes, plan.ReactionMinutes);

        return new SlaInterval
        {
            Id = Guid.CreateVersion7(),
            WorkOrderId = workOrderId,
            IntervalIndex = intervalIndex,
            SlaRuleId = plan.SlaRuleId,
            Priority = plan.Priority,
            TriggerEventId = triggerEventId,
            StartedAt = startedAt,
            ReactionDeadline = startedAt.AddMinutes(plan.ReactionMinutes),
            ResolutionDeadline = startedAt.AddMinutes(plan.ResolutionMinutes),
        };
    }

    /// <summary>
    /// Фиксирует принятие наряда организацией. Не останавливает интервал: срок устранения
    /// продолжает течь до принятия результата работ.
    /// </summary>
    /// <param name="metAt">Момент принятия наряда.</param>
    /// <exception cref="InvalidOperationException">Интервал остановлен или реакция уже зафиксирована.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Момент раньше запуска интервала.</exception>
    public void MarkReactionMet(DateTimeOffset metAt)
    {
        if (!IsActive)
        {
            throw new InvalidOperationException("Интервал SLA уже остановлен.");
        }

        if (ReactionMetAt is not null)
        {
            throw new InvalidOperationException("Реакция по интервалу SLA уже зафиксирована.");
        }

        if (metAt < StartedAt)
        {
            throw new ArgumentOutOfRangeException(
                nameof(metAt),
                metAt,
                "Момент реакции не может быть раньше запуска интервала.");
        }

        ReactionMetAt = metAt;
    }

    /// <summary>
    /// Останавливает активный интервал.
    /// </summary>
    /// <param name="reason">Причина остановки.</param>
    /// <param name="stoppedAt">Момент остановки.</param>
    /// <exception cref="InvalidOperationException">Интервал уже остановлен.</exception>
    public void Stop(SlaStopReason reason, DateTimeOffset stoppedAt)
    {
        if (!IsActive)
        {
            throw new InvalidOperationException("Интервал SLA уже остановлен.");
        }

        if (stoppedAt < StartedAt)
        {
            throw new ArgumentOutOfRangeException(
                nameof(stoppedAt),
                stoppedAt,
                "Момент остановки не может быть раньше запуска интервала.");
        }

        StoppedAt = stoppedAt;
        StopReason = reason;
    }

    /// <summary>Восстанавливает параметры норматива для нового интервала.</summary>
    /// <returns>Норматив, рассчитанный по срокам этого интервала.</returns>
    public SlaPlan RestorePlan()
    {
        var reactionMinutes = (int)Math.Round((ReactionDeadline - StartedAt).TotalMinutes);
        var resolutionMinutes = (int)Math.Round((ResolutionDeadline - StartedAt).TotalMinutes);

        return new SlaPlan(SlaRuleId, Priority, reactionMinutes, resolutionMinutes);
    }
}
