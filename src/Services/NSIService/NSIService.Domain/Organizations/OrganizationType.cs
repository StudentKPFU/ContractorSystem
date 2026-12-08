namespace NSIService.Domain.Organizations;

/// <summary>
/// Тип организации: определяет, может ли она владеть зоной и получать наряд напрямую.
/// </summary>
/// <remarks>
/// Коды типов фиксированы справочником (см. <see cref="ManagementCompany"/> и соседние константы)
/// и совпадают с значениями, которые ожидает маршрутизация Dispatch.
/// </remarks>
public sealed class OrganizationType
{
    /// <summary>Управляющая компания.</summary>
    public const string ManagementCompany = "ManagementCompany";

    /// <summary>Ресурсоснабжающая организация.</summary>
    public const string ResourceSupply = "ResourceSupply";

    /// <summary>Дорожная служба.</summary>
    public const string RoadService = "RoadService";

    /// <summary>Лифтовая организация.</summary>
    public const string Elevator = "Elevator";

    /// <summary>Прочие организации.</summary>
    public const string Other = "Other";

    private OrganizationType()
    {
    }

    private OrganizationType(string code, string name, bool canOwnCoverage, bool canReceiveFromDispatch)
    {
        Code = code;
        Name = name;
        CanOwnCoverage = canOwnCoverage;
        CanReceiveFromDispatch = canReceiveFromDispatch;
        IsActive = true;
    }

    /// <summary>Код типа, первичный ключ справочника.</summary>
    public string Code { get; private set; } = string.Empty;

    /// <summary>Наименование типа.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Может ли организация этого типа иметь зону обслуживания.</summary>
    public bool CanOwnCoverage { get; private set; }

    /// <summary>Может ли организация этого типа получить наряд напрямую.</summary>
    public bool CanReceiveFromDispatch { get; private set; }

    /// <summary>Признак использования типа в справочниках.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Создаёт тип организации.</summary>
    /// <param name="code">Код типа.</param>
    /// <param name="name">Наименование.</param>
    /// <param name="canOwnCoverage">Может ли тип владеть зоной обслуживания.</param>
    /// <param name="canReceiveFromDispatch">Может ли тип получать наряд напрямую.</param>
    /// <returns>Новый тип организации.</returns>
    public static OrganizationType Create(string code, string name, bool canOwnCoverage, bool canReceiveFromDispatch)
        => new(
            Guard.NotEmpty(code, nameof(code), 64),
            Guard.NotEmpty(name, nameof(name), 200),
            canOwnCoverage,
            canReceiveFromDispatch);

    /// <summary>Выводит тип из справочников.</summary>
    public void Deactivate() => IsActive = false;
}
