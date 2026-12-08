namespace NSIService.Domain.Assets;

/// <summary>
/// Улица города — адресная привязка объектов.
/// </summary>
/// <remarks>
/// Осевая линия улицы появится вместе с PostGIS (N-03); до этого хранится только наименование.
/// </remarks>
public sealed class Street
{
    private Street()
    {
    }

    private Street(Guid id, Guid cityId, string name, string? nameFull)
    {
        Id = id;
        CityId = cityId;
        Name = name;
        NameFull = nameFull;
        IsActive = true;
    }

    /// <summary>Идентификатор улицы.</summary>
    public Guid Id { get; private set; }

    /// <summary>Город.</summary>
    public Guid CityId { get; private set; }

    /// <summary>Краткое наименование улицы.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Полное наименование с типом: «улица Ленина».</summary>
    public string? NameFull { get; private set; }

    /// <summary>Признак использования улицы в справочниках.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Создаёт улицу.</summary>
    /// <param name="id">Идентификатор улицы.</param>
    /// <param name="cityId">Город.</param>
    /// <param name="name">Краткое наименование.</param>
    /// <param name="nameFull">Полное наименование.</param>
    /// <returns>Новая улица.</returns>
    public static Street Create(Guid id, Guid cityId, string name, string? nameFull = null)
        => new(
            Guard.NotEmpty(id, nameof(id)),
            Guard.NotEmpty(cityId, nameof(cityId)),
            Guard.NotEmpty(name, nameof(name), 200),
            Guard.Optional(nameFull, nameof(nameFull), 300));

    /// <summary>Выводит улицу из справочников.</summary>
    public void Deactivate() => IsActive = false;
}
