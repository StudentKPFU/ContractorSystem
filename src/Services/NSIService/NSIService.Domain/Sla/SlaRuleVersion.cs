namespace NSIService.Domain.Sla;

/// <summary>
/// Версия норматива SLA: история изменений сроков реакции и устранения.
/// </summary>
public sealed class SlaRuleVersion
{
    private SlaRuleVersion()
    {
    }

    private SlaRuleVersion(
        Guid id,
        Guid slaRuleId,
        long versionNumber,
        int reactionMinutes,
        int resolutionMinutes,
        DateTimeOffset changedAt,
        string changedBy)
    {
        Id = id;
        SlaRuleId = slaRuleId;
        VersionNumber = versionNumber;
        ReactionMinutes = reactionMinutes;
        ResolutionMinutes = resolutionMinutes;
        ChangedAt = changedAt;
        ChangedBy = changedBy;
    }

    /// <summary>Идентификатор версии.</summary>
    public Guid Id { get; private set; }

    /// <summary>Норматив, к которому относится версия.</summary>
    public Guid SlaRuleId { get; private set; }

    /// <summary>Номер версии, возрастает от 1.</summary>
    public long VersionNumber { get; private set; }

    /// <summary>Норматив реакции в минутах.</summary>
    public int ReactionMinutes { get; private set; }

    /// <summary>Норматив устранения в минутах.</summary>
    public int ResolutionMinutes { get; private set; }

    /// <summary>Момент изменения.</summary>
    public DateTimeOffset ChangedAt { get; private set; }

    /// <summary>Кто изменил норматив.</summary>
    public string ChangedBy { get; private set; } = string.Empty;

    /// <summary>Создаёт версию норматива.</summary>
    /// <param name="id">Идентификатор версии.</param>
    /// <param name="slaRuleId">Норматив.</param>
    /// <param name="versionNumber">Номер версии.</param>
    /// <param name="reactionMinutes">Норматив реакции в минутах.</param>
    /// <param name="resolutionMinutes">Норматив устранения в минутах.</param>
    /// <param name="changedAt">Момент изменения.</param>
    /// <param name="changedBy">Кто изменил.</param>
    /// <returns>Новая версия норматива.</returns>
    public static SlaRuleVersion Create(
        Guid id,
        Guid slaRuleId,
        long versionNumber,
        int reactionMinutes,
        int resolutionMinutes,
        DateTimeOffset changedAt,
        string changedBy)
    {
        if (versionNumber <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(versionNumber), versionNumber, "Номер версии начинается с 1.");
        }

        return new SlaRuleVersion(
            Guard.NotEmpty(id, nameof(id)),
            Guard.NotEmpty(slaRuleId, nameof(slaRuleId)),
            versionNumber,
            Guard.Positive(reactionMinutes, nameof(reactionMinutes)),
            Guard.Positive(resolutionMinutes, nameof(resolutionMinutes)),
            changedAt,
            Guard.NotEmpty(changedBy, nameof(changedBy), 200));
    }
}
