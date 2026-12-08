namespace NSIService.Domain.Assets;

/// <summary>
/// Вид объекта инфраструктуры: определяет набор применимых атрибутов и вид геометрии.
/// </summary>
public sealed class AssetKind
{
    private AssetKind()
    {
    }

    private AssetKind(string code, string name, AssetGeometryKind geometryKind, string categoryGroup, bool hasFloors, bool hasLength)
    {
        Code = code;
        Name = name;
        GeometryKind = geometryKind;
        CategoryGroup = categoryGroup;
        HasFloors = hasFloors;
        HasLength = hasLength;
        IsActive = true;
    }

    /// <summary>Код вида объекта, первичный ключ справочника.</summary>
    public string Code { get; private set; } = string.Empty;

    /// <summary>Наименование вида.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Вид геометрии объекта этого вида.</summary>
    public AssetGeometryKind GeometryKind { get; private set; }

    /// <summary>Группа категорий: ЖКХ, Дорожное, Благоустройство, Освещение, Транспорт, Прочее.</summary>
    public string CategoryGroup { get; private set; } = string.Empty;

    /// <summary>Применим ли атрибут этажности.</summary>
    public bool HasFloors { get; private set; }

    /// <summary>Применим ли атрибут протяжённости.</summary>
    public bool HasLength { get; private set; }

    /// <summary>Признак использования вида в справочниках.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Создаёт вид объекта.</summary>
    /// <param name="code">Код вида.</param>
    /// <param name="name">Наименование.</param>
    /// <param name="geometryKind">Вид геометрии.</param>
    /// <param name="categoryGroup">Группа категорий.</param>
    /// <param name="hasFloors">Применим ли атрибут этажности.</param>
    /// <param name="hasLength">Применим ли атрибут протяжённости.</param>
    /// <returns>Новый вид объекта.</returns>
    public static AssetKind Create(
        string code,
        string name,
        AssetGeometryKind geometryKind,
        string categoryGroup,
        bool hasFloors = false,
        bool hasLength = false)
        => new(
            Guard.NotEmpty(code, nameof(code), 64),
            Guard.NotEmpty(name, nameof(name), 200),
            geometryKind,
            Guard.NotEmpty(categoryGroup, nameof(categoryGroup), 64),
            hasFloors,
            hasLength);

    /// <summary>Выводит вид из справочников.</summary>
    public void Deactivate() => IsActive = false;
}
