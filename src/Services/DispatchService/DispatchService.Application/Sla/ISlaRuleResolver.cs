namespace DispatchService.Application.Sla;

/// <summary>
/// Результат подбора норматива SLA по категории, городу и приоритету.
/// </summary>
/// <param name="IsResolved">Подобран ли ровно один активный норматив.</param>
/// <param name="SlaRuleId">Идентификатор норматива из NSI.</param>
/// <param name="Priority">Приоритет, по которому выбран норматив.</param>
/// <param name="ReactionMinutes">Норматив реакции, минуты.</param>
/// <param name="ResolutionMinutes">Норматив устранения, минуты.</param>
/// <param name="Reason">Причина, если норматив не подобран.</param>
public sealed record SlaRuleResolution(
    bool IsResolved,
    Guid SlaRuleId,
    string Priority,
    int ReactionMinutes,
    int ResolutionMinutes,
    string Reason)
{
    /// <summary>Создаёт успешный результат.</summary>
    public static SlaRuleResolution Resolved(Guid slaRuleId, string priority, int reactionMinutes, int resolutionMinutes)
        => new(true, slaRuleId, priority, reactionMinutes, resolutionMinutes, string.Empty);

    /// <summary>Создаёт результат с причиной отсутствия подходящего норматива.</summary>
    public static SlaRuleResolution Unresolved(string reason)
        => new(false, Guid.Empty, string.Empty, 0, 0, reason);
}

/// <summary>
/// Подбирает норматив SLA по категории и городу.
/// </summary>
/// <remarks>
/// Приоритет берётся из категории инцидента (<c>defaultPriority</c>), пока событие
/// <c>IncidentCreated</c> его не передаёт. Норматив должен быть ровно один: неоднозначность
/// конфигурации не скрывается выбором случайной строки.
/// </remarks>
public interface ISlaRuleResolver
{
    /// <summary>Подбирает активный норматив для категории и города.</summary>
    /// <param name="categoryCode">Код категории инцидента.</param>
    /// <param name="cityCode">Код города объекта.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат подбора.</returns>
    Task<SlaRuleResolution> ResolveAsync(
        string categoryCode,
        string cityCode,
        CancellationToken cancellationToken);
}
