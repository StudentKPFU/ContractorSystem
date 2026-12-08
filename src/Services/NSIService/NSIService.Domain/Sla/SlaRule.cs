using NSIService.Domain.Catalog;

namespace NSIService.Domain.Sla;

/// <summary>
/// Норматив SLA: сколько времени даётся на реакцию и на устранение инцидента категории.
/// </summary>
/// <remarks>
/// Расчёт круглосуточный, без рабочего календаря (ADR-014). История изменений нормативa ведётся
/// отдельно (<see cref="SlaRuleVersion"/>), действующая запись помечается <see cref="IsActive"/>.
/// </remarks>
public sealed class SlaRule
{
    private SlaRule()
    {
    }

    private SlaRule(
        Guid id,
        string categoryCode,
        string cityCode,
        IncidentPriority priority,
        int reactionMinutes,
        int resolutionMinutes,
        Guid? catalogVersionId,
        DateTimeOffset validFrom)
    {
        Id = id;
        CategoryCode = categoryCode;
        CityCode = cityCode;
        Priority = priority;
        ReactionMinutes = reactionMinutes;
        ResolutionMinutes = resolutionMinutes;
        CatalogVersionId = catalogVersionId;
        ValidFrom = validFrom;
        IsActive = true;
    }

    /// <summary>Идентификатор норматива.</summary>
    public Guid Id { get; private set; }

    /// <summary>Код категории инцидента.</summary>
    public string CategoryCode { get; private set; } = string.Empty;

    /// <summary>Код города.</summary>
    public string CityCode { get; private set; } = string.Empty;

    /// <summary>Приоритет, для которого действует норматив.</summary>
    public IncidentPriority Priority { get; private set; }

    /// <summary>Норматив реакции, минуты.</summary>
    public int ReactionMinutes { get; private set; }

    /// <summary>Норматив устранения, минуты.</summary>
    public int ResolutionMinutes { get; private set; }

    /// <summary>Версия каталога, в которой норматив опубликован.</summary>
    public Guid? CatalogVersionId { get; private set; }

    /// <summary>Начало действия норматива.</summary>
    public DateTimeOffset ValidFrom { get; private set; }

    /// <summary>Признак действия норматива.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Создаёт норматив SLA.</summary>
    /// <param name="id">Идентификатор норматива.</param>
    /// <param name="categoryCode">Код категории инцидента.</param>
    /// <param name="cityCode">Код города.</param>
    /// <param name="priority">Приоритет.</param>
    /// <param name="reactionMinutes">Норматив реакции в минутах.</param>
    /// <param name="resolutionMinutes">Норматив устранения в минутах.</param>
    /// <param name="validFrom">Начало действия.</param>
    /// <param name="catalogVersionId">Версия каталога.</param>
    /// <returns>Новый норматив.</returns>
    public static SlaRule Create(
        Guid id,
        string categoryCode,
        string cityCode,
        IncidentPriority priority,
        int reactionMinutes,
        int resolutionMinutes,
        DateTimeOffset validFrom,
        Guid? catalogVersionId = null)
    {
        if (resolutionMinutes < reactionMinutes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(resolutionMinutes),
                resolutionMinutes,
                "Устранение не может быть короче реакции.");
        }

        return new SlaRule(
            Guard.NotEmpty(id, nameof(id)),
            Guard.NotEmpty(categoryCode, nameof(categoryCode), 64),
            Guard.NotEmpty(cityCode, nameof(cityCode), 32),
            priority,
            Guard.Positive(reactionMinutes, nameof(reactionMinutes)),
            Guard.Positive(resolutionMinutes, nameof(resolutionMinutes)),
            catalogVersionId,
            validFrom);
    }

    /// <summary>Выводит норматив из действия.</summary>
    public void Deactivate() => IsActive = false;
}
