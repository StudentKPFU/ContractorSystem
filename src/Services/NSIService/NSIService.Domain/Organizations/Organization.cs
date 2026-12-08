namespace NSIService.Domain.Organizations;

/// <summary>
/// Организация-подрядчик: управляющая компания, ресурсоснабжающая организация, дорожная служба.
/// </summary>
/// <remarks>
/// Идентификатор приходит из OpenLDAP как <c>entryUUID</c> записи организации (ADR-016): переименование
/// организации в каталоге не меняет ключ и не рвёт связи с нарядами и зонами. <see cref="Code"/> —
/// читаемый код из <c>employeeNumber</c> только для отображения и отладки.
/// </remarks>
public sealed class Organization
{
    private Organization()
    {
    }

    private Organization(
        Guid id,
        string code,
        Guid cityId,
        string organizationTypeCode,
        string legalName,
        OrganizationStatus status,
        bool isIndependentCrew,
        DateTimeOffset validFrom,
        DateTimeOffset? validTo,
        string? inn,
        string? kpp)
    {
        Id = id;
        Code = code;
        CityId = cityId;
        OrganizationTypeCode = organizationTypeCode;
        LegalName = legalName;
        Status = status;
        IsIndependentCrew = isIndependentCrew;
        ValidFrom = validFrom;
        ValidTo = validTo;
        Inn = inn;
        Kpp = kpp;
    }

    /// <summary>Идентификатор организации, совпадает с <c>entryUUID</c> в OpenLDAP.</summary>
    public Guid Id { get; private set; }

    /// <summary>Читаемый код организации, уникальный в пределах системы.</summary>
    public string Code { get; private set; } = string.Empty;

    /// <summary>Город, в котором работает организация.</summary>
    public Guid CityId { get; private set; }

    /// <summary>Код типа организации.</summary>
    public string OrganizationTypeCode { get; private set; } = string.Empty;

    /// <summary>Юридическое наименование.</summary>
    public string LegalName { get; private set; } = string.Empty;

    /// <summary>ИНН, справочный реквизит.</summary>
    public string? Inn { get; private set; }

    /// <summary>КПП, справочный реквизит.</summary>
    public string? Kpp { get; private set; }

    /// <summary>Состояние организации.</summary>
    public OrganizationStatus Status { get; private set; }

    /// <summary>Признак независимой бригады: работает без закреплённого полигона.</summary>
    public bool IsIndependentCrew { get; private set; }

    /// <summary>Начало действия записи.</summary>
    public DateTimeOffset ValidFrom { get; private set; }

    /// <summary>Окончание действия записи; <c>null</c> — действует.</summary>
    public DateTimeOffset? ValidTo { get; private set; }

    /// <summary>Создаёт организацию.</summary>
    /// <param name="id">Идентификатор из OpenLDAP.</param>
    /// <param name="code">Читаемый код организации.</param>
    /// <param name="cityId">Город.</param>
    /// <param name="organizationTypeCode">Код типа организации.</param>
    /// <param name="legalName">Юридическое наименование.</param>
    /// <param name="validFrom">Начало действия записи.</param>
    /// <param name="isIndependentCrew">Признак независимой бригады.</param>
    /// <param name="inn">ИНН.</param>
    /// <param name="kpp">КПП.</param>
    /// <returns>Новая организация.</returns>
    public static Organization Create(
        Guid id,
        string code,
        Guid cityId,
        string organizationTypeCode,
        string legalName,
        DateTimeOffset validFrom,
        bool isIndependentCrew = false,
        string? inn = null,
        string? kpp = null)
        => new(
            Guard.NotEmpty(id, nameof(id)),
            Guard.NotEmpty(code, nameof(code), 32),
            Guard.NotEmpty(cityId, nameof(cityId)),
            Guard.NotEmpty(organizationTypeCode, nameof(organizationTypeCode), 64),
            Guard.NotEmpty(legalName, nameof(legalName), 300),
            OrganizationStatus.Active,
            isIndependentCrew,
            validFrom,
            validTo: null,
            Guard.Optional(inn, nameof(inn), 12),
            Guard.Optional(kpp, nameof(kpp), 9));

    /// <summary>Меняет состояние организации.</summary>
    /// <param name="status">Новое состояние.</param>
    public void ChangeStatus(OrganizationStatus status) => Status = status;

    /// <summary>Прекращает действие записи организации.</summary>
    /// <param name="at">Момент прекращения.</param>
    public void Terminate(DateTimeOffset at)
    {
        if (at <= ValidFrom)
        {
            throw new ArgumentOutOfRangeException(nameof(at), at, "Окончание действия должно быть позже начала.");
        }

        Status = OrganizationStatus.Terminated;
        ValidTo = at;
    }
}
