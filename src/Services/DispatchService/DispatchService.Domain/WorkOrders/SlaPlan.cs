namespace DispatchService.Domain.WorkOrders;

/// <summary>
/// Данные норматива SLA, выбранного для запуска интервала.
/// </summary>
/// <param name="SlaRuleId">Идентификатор норматива из NSI.</param>
/// <param name="Priority">Приоритет, по которому выбран норматив.</param>
/// <param name="ReactionMinutes">Норматив реакции, минуты.</param>
/// <param name="ResolutionMinutes">Норматив устранения, минуты.</param>
public sealed record SlaPlan(
    Guid SlaRuleId,
    string Priority,
    int ReactionMinutes,
    int ResolutionMinutes);
