namespace NSIService.Domain.Employees;

/// <summary>
/// Бригада организации-подрядчика.
/// </summary>
/// <remarks>
/// Состав бригады хранится отдельно (<see cref="TeamMember"/>): наряд можно назначить одному
/// исполнителю, части бригады или всей бригаде. Ссылка на бригадира — идентификатор сотрудника
/// из OpenLDAP, а не отдельная сущность.
/// </remarks>
public sealed class ContractorTeam
{
    private ContractorTeam()
    {
    }

    private ContractorTeam(
        Guid id,
        Guid organizationId,
        string name,
        TeamKind kind,
        Guid? foremanUserId,
        int memberCount,
        Guid? catalogVersionId)
    {
        Id = id;
        OrganizationId = organizationId;
        Name = name;
        Kind = kind;
        ForemanUserId = foremanUserId;
        MemberCount = memberCount;
        CatalogVersionId = catalogVersionId;
        IsActive = true;
    }

    /// <summary>Идентификатор бригады.</summary>
    public Guid Id { get; private set; }

    /// <summary>Организация бригады.</summary>
    public Guid OrganizationId { get; private set; }

    /// <summary>Наименование бригады.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Вид бригады.</summary>
    public TeamKind Kind { get; private set; }

    /// <summary>Идентификатор штатного бригадира из OpenLDAP.</summary>
    public Guid? ForemanUserId { get; private set; }

    /// <summary>Заявленная численность бригады.</summary>
    public int MemberCount { get; private set; }

    /// <summary>Версия каталога, в которой бригада опубликована.</summary>
    public Guid? CatalogVersionId { get; private set; }

    /// <summary>Признак использования бригады.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Создаёт бригаду.</summary>
    /// <param name="id">Идентификатор бригады.</param>
    /// <param name="organizationId">Организация.</param>
    /// <param name="name">Наименование.</param>
    /// <param name="kind">Вид бригады.</param>
    /// <param name="foremanUserId">Идентификатор штатного бригадира.</param>
    /// <param name="memberCount">Заявленная численность.</param>
    /// <param name="catalogVersionId">Версия каталога.</param>
    /// <returns>Новая бригада.</returns>
    public static ContractorTeam Create(
        Guid id,
        Guid organizationId,
        string name,
        TeamKind kind,
        Guid? foremanUserId = null,
        int memberCount = 0,
        Guid? catalogVersionId = null)
        => new(
            Guard.NotEmpty(id, nameof(id)),
            Guard.NotEmpty(organizationId, nameof(organizationId)),
            Guard.NotEmpty(name, nameof(name), 200),
            kind,
            foremanUserId,
            Guard.NonNegative(memberCount, nameof(memberCount)),
            catalogVersionId);

    /// <summary>Выводит бригаду из справочников.</summary>
    public void Deactivate() => IsActive = false;
}
