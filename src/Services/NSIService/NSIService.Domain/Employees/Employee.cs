namespace NSIService.Domain.Employees;

/// <summary>
/// Сотрудник организации.
/// </summary>
/// <remarks>
/// Идентификатор — <c>entryUUID</c> записи сотрудника в OpenLDAP (ADR-016), он же приходит
/// в токене как <c>employeeId</c>. Поэтому ключ NSI и ключ Keycloak совпадают без синхронизации.
/// </remarks>
public sealed class Employee
{
    private Employee()
    {
    }

    private Employee(
        Guid id,
        Guid organizationId,
        string displayName,
        EmployeeRole role,
        bool canBeLead,
        EmployeeStatus status,
        DateTimeOffset validFrom,
        DateTimeOffset? validTo,
        DateTimeOffset updatedAt)
    {
        Id = id;
        OrganizationId = organizationId;
        DisplayName = displayName;
        Role = role;
        CanBeLead = canBeLead;
        Status = status;
        ValidFrom = validFrom;
        ValidTo = validTo;
        UpdatedAt = updatedAt;
    }

    /// <summary>Идентификатор сотрудника, совпадает с <c>entryUUID</c> в OpenLDAP.</summary>
    public Guid Id { get; private set; }

    /// <summary>Организация сотрудника.</summary>
    public Guid OrganizationId { get; private set; }

    /// <summary>Отображаемое имя.</summary>
    public string DisplayName { get; private set; } = string.Empty;

    /// <summary>Роль сотрудника.</summary>
    public EmployeeRole Role { get; private set; }

    /// <summary>Может ли сотрудник быть главным на групповой задаче.</summary>
    public bool CanBeLead { get; private set; }

    /// <summary>Состояние сотрудника.</summary>
    public EmployeeStatus Status { get; private set; }

    /// <summary>Начало действия записи.</summary>
    public DateTimeOffset ValidFrom { get; private set; }

    /// <summary>Окончание действия записи; <c>null</c> — действует.</summary>
    public DateTimeOffset? ValidTo { get; private set; }

    /// <summary>Момент последнего изменения.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Создаёт сотрудника.</summary>
    /// <param name="id">Идентификатор из OpenLDAP.</param>
    /// <param name="organizationId">Организация.</param>
    /// <param name="displayName">Отображаемое имя.</param>
    /// <param name="role">Роль.</param>
    /// <param name="validFrom">Начало действия записи.</param>
    /// <param name="canBeLead">Может ли быть главным на задаче.</param>
    /// <returns>Новый сотрудник.</returns>
    public static Employee Create(
        Guid id,
        Guid organizationId,
        string displayName,
        EmployeeRole role,
        DateTimeOffset validFrom,
        bool canBeLead = false)
        => new(
            Guard.NotEmpty(id, nameof(id)),
            Guard.NotEmpty(organizationId, nameof(organizationId)),
            Guard.NotEmpty(displayName, nameof(displayName), 200),
            role,
            canBeLead,
            EmployeeStatus.Active,
            validFrom,
            validTo: null,
            validFrom);

    /// <summary>Отстраняет сотрудника от работы.</summary>
    /// <param name="at">Момент изменения.</param>
    public void Suspend(DateTimeOffset at)
    {
        Status = EmployeeStatus.Suspended;
        UpdatedAt = at;
    }

    /// <summary>Возвращает сотрудника к работе.</summary>
    /// <param name="at">Момент изменения.</param>
    public void Activate(DateTimeOffset at)
    {
        if (Status == EmployeeStatus.Dismissed)
        {
            throw new InvalidOperationException("Уволенного сотрудника нельзя вернуть к работе.");
        }

        Status = EmployeeStatus.Active;
        UpdatedAt = at;
    }

    /// <summary>Увольняет сотрудника и закрывает запись.</summary>
    /// <param name="at">Момент увольнения.</param>
    public void Dismiss(DateTimeOffset at)
    {
        if (at <= ValidFrom)
        {
            throw new ArgumentOutOfRangeException(nameof(at), at, "Увольнение должно быть позже начала действия записи.");
        }

        Status = EmployeeStatus.Dismissed;
        ValidTo = at;
        UpdatedAt = at;
    }
}
