namespace NSIService.Domain.Assets;

/// <summary>
/// Адрес объекта инфраструктуры.
/// </summary>
/// <remarks>
/// У одного объекта может быть несколько адресов (например, дом с несколькими корпусами),
/// но основной адрес только один — это гарантирует частичный уникальный индекс в базе.
/// </remarks>
public sealed class FacilityAddress
{
    private FacilityAddress()
    {
    }

    private FacilityAddress(
        Guid id,
        Guid facilityId,
        string street,
        string house,
        string? building,
        string? entranceInfo,
        string? postalCode,
        bool isPrimary)
    {
        Id = id;
        FacilityId = facilityId;
        Street = street;
        House = house;
        Building = building;
        EntranceInfo = entranceInfo;
        PostalCode = postalCode;
        IsPrimary = isPrimary;
    }

    /// <summary>Идентификатор адреса.</summary>
    public Guid Id { get; private set; }

    /// <summary>Объект инфраструктуры.</summary>
    public Guid FacilityId { get; private set; }

    /// <summary>Улица.</summary>
    public string Street { get; private set; } = string.Empty;

    /// <summary>Номер дома.</summary>
    public string House { get; private set; } = string.Empty;

    /// <summary>Корпус или строение.</summary>
    public string? Building { get; private set; }

    /// <summary>Информация о подъезде, только для зданий.</summary>
    public string? EntranceInfo { get; private set; }

    /// <summary>Почтовый индекс.</summary>
    public string? PostalCode { get; private set; }

    /// <summary>Признак основного адреса объекта.</summary>
    public bool IsPrimary { get; private set; }

    /// <summary>Создаёт адрес объекта.</summary>
    /// <param name="id">Идентификатор адреса.</param>
    /// <param name="facilityId">Объект инфраструктуры.</param>
    /// <param name="street">Улица.</param>
    /// <param name="house">Номер дома.</param>
    /// <param name="building">Корпус или строение.</param>
    /// <param name="entranceInfo">Информация о подъезде.</param>
    /// <param name="postalCode">Почтовый индекс.</param>
    /// <param name="isPrimary">Признак основного адреса.</param>
    /// <returns>Новый адрес.</returns>
    public static FacilityAddress Create(
        Guid id,
        Guid facilityId,
        string street,
        string house,
        string? building = null,
        string? entranceInfo = null,
        string? postalCode = null,
        bool isPrimary = false)
        => new(
            Guard.NotEmpty(id, nameof(id)),
            Guard.NotEmpty(facilityId, nameof(facilityId)),
            Guard.NotEmpty(street, nameof(street), 200),
            Guard.NotEmpty(house, nameof(house), 32),
            Guard.Optional(building, nameof(building), 32),
            Guard.Optional(entranceInfo, nameof(entranceInfo), 200),
            Guard.Optional(postalCode, nameof(postalCode), 16),
            isPrimary);
}
