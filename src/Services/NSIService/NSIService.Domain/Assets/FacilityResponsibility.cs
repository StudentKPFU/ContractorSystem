namespace NSIService.Domain.Assets;

/// <summary>
/// Ответственность организации за объект по конкретной категории инцидента.
/// </summary>
/// <remarks>
/// Ответственность за объект приоритетнее зоны обслуживания (ADR-004): если запись действует,
/// маршрутизация Dispatch выбирает организацию из неё, не глядя на полигоны.
/// Закрытая запись (с <see cref="ValidTo"/>) остаётся в истории; действующая — ровно одна
/// на пару «объект + категория», это гарантирует частичный уникальный индекс в базе.
/// </remarks>
public sealed class FacilityResponsibility
{
    private FacilityResponsibility()
    {
    }

    private FacilityResponsibility(
        Guid id,
        Guid facilityId,
        string categoryCode,
        Guid organizationId,
        int priority,
        DateTimeOffset validFrom,
        DateTimeOffset? validTo,
        ResponsibilitySource assignedBy,
        DateTimeOffset createdAt)
    {
        Id = id;
        FacilityId = facilityId;
        CategoryCode = categoryCode;
        OrganizationId = organizationId;
        Priority = priority;
        ValidFrom = validFrom;
        ValidTo = validTo;
        AssignedBy = assignedBy;
        CreatedAt = createdAt;
    }

    /// <summary>Идентификатор записи.</summary>
    public Guid Id { get; private set; }

    /// <summary>Объект инфраструктуры.</summary>
    public Guid FacilityId { get; private set; }

    /// <summary>Код категории инцидента.</summary>
    public string CategoryCode { get; private set; } = string.Empty;

    /// <summary>Ответственная организация.</summary>
    public Guid OrganizationId { get; private set; }

    /// <summary>Приоритет записи, если для пары допустимо уточнение.</summary>
    public int Priority { get; private set; }

    /// <summary>Начало действия ответственности.</summary>
    public DateTimeOffset ValidFrom { get; private set; }

    /// <summary>Окончание действия; <c>null</c> — ответственность действует.</summary>
    public DateTimeOffset? ValidTo { get; private set; }

    /// <summary>Источник записи.</summary>
    public ResponsibilitySource AssignedBy { get; private set; }

    /// <summary>Момент создания записи.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Создаёт запись об ответственности.</summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="facilityId">Объект инфраструктуры.</param>
    /// <param name="categoryCode">Код категории инцидента.</param>
    /// <param name="organizationId">Ответственная организация.</param>
    /// <param name="validFrom">Начало действия.</param>
    /// <param name="createdAt">Момент создания записи.</param>
    /// <param name="priority">Приоритет записи.</param>
    /// <param name="assignedBy">Источник записи.</param>
    /// <returns>Новая запись об ответственности.</returns>
    public static FacilityResponsibility Create(
        Guid id,
        Guid facilityId,
        string categoryCode,
        Guid organizationId,
        DateTimeOffset validFrom,
        DateTimeOffset createdAt,
        int priority = 0,
        ResponsibilitySource assignedBy = ResponsibilitySource.Nsi)
        => new(
            Guard.NotEmpty(id, nameof(id)),
            Guard.NotEmpty(facilityId, nameof(facilityId)),
            Guard.NotEmpty(categoryCode, nameof(categoryCode), 64),
            Guard.NotEmpty(organizationId, nameof(organizationId)),
            Guard.NonNegative(priority, nameof(priority)),
            validFrom,
            validTo: null,
            assignedBy,
            createdAt);

    /// <summary>Закрывает действующую ответственность.</summary>
    /// <param name="at">Момент окончания действия.</param>
    public void Close(DateTimeOffset at)
    {
        if (ValidTo is not null)
        {
            throw new InvalidOperationException("Ответственность уже закрыта.");
        }

        if (at <= ValidFrom)
        {
            throw new ArgumentOutOfRangeException(nameof(at), at, "Окончание действия должно быть позже начала.");
        }

        ValidTo = at;
    }
}
