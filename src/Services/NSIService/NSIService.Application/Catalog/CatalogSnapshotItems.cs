namespace NSIService.Application.Catalog;

/// <summary>
/// Содержимое снимка справочника: заполняется только набор, относящийся к запрошенному scope.
/// </summary>
/// <remarks>
/// Наборы значений намеренно представлены строками, а не enum'ами: снимок — внешний контракт
/// для проекций Dispatch, и его формат не должен меняться при переименовании перечисления в коде.
/// </remarks>
public sealed record CatalogSnapshotItems
{
    /// <summary>Города.</summary>
    public IReadOnlyList<CityItem> Cities { get; init; } = [];

    /// <summary>Организации.</summary>
    public IReadOnlyList<OrganizationItem> Organizations { get; init; } = [];

    /// <summary>Типы организаций.</summary>
    public IReadOnlyList<OrganizationTypeItem> OrganizationTypes { get; init; } = [];

    /// <summary>Категории инцидентов.</summary>
    public IReadOnlyList<CategoryItem> Categories { get; init; } = [];

    /// <summary>Виды объектов.</summary>
    public IReadOnlyList<AssetKindItem> AssetKinds { get; init; } = [];

    /// <summary>Улицы.</summary>
    public IReadOnlyList<StreetItem> Streets { get; init; } = [];

    /// <summary>Объекты инфраструктуры.</summary>
    public IReadOnlyList<FacilityItem> Facilities { get; init; } = [];

    /// <summary>Адреса объектов.</summary>
    public IReadOnlyList<FacilityAddressItem> Addresses { get; init; } = [];

    /// <summary>Ответственность организаций за объекты.</summary>
    public IReadOnlyList<FacilityResponsibilityItem> Responsibilities { get; init; } = [];

    /// <summary>Зоны обслуживания организаций.</summary>
    public IReadOnlyList<CoverageAreaItem> CoverageAreas { get; init; } = [];

    /// <summary>Сотрудники.</summary>
    public IReadOnlyList<EmployeeItem> Employees { get; init; } = [];

    /// <summary>Бригады.</summary>
    public IReadOnlyList<TeamItem> Teams { get; init; } = [];

    /// <summary>Состав бригад.</summary>
    public IReadOnlyList<TeamMemberItem> TeamMembers { get; init; } = [];

    /// <summary>Нормативы SLA.</summary>
    public IReadOnlyList<SlaRuleItem> SlaRules { get; init; } = [];
}

/// <summary>Город в снимке справочника.</summary>
/// <param name="Code">Читаемый код города.</param>
/// <param name="Name">Наименование.</param>
/// <param name="Timezone">Часовой пояс IANA.</param>
/// <param name="IsActive">Признак использования.</param>
/// <param name="BoundaryWkb">Граница города в base64 EWKB; <c>null</c>, если не задана.</param>
public sealed record CityItem(
    string Code,
    string Name,
    string Timezone,
    bool IsActive,
    string? BoundaryWkb = null);

/// <summary>Организация в снимке справочника.</summary>
/// <param name="Id">Идентификатор, совпадает с <c>entryUUID</c> в OpenLDAP.</param>
/// <param name="Code">Читаемый код.</param>
/// <param name="CityCode">Код города.</param>
/// <param name="OrganizationTypeCode">Код типа организации.</param>
/// <param name="LegalName">Юридическое наименование.</param>
/// <param name="Status">Состояние: <c>Active</c>, <c>Suspended</c>, <c>Terminated</c>.</param>
/// <param name="IsIndependentCrew">Признак независимой бригады.</param>
public sealed record OrganizationItem(
    Guid Id,
    string Code,
    string CityCode,
    string OrganizationTypeCode,
    string LegalName,
    string Status,
    bool IsIndependentCrew);

/// <summary>Тип организации в снимке справочника.</summary>
/// <param name="Code">Код типа.</param>
/// <param name="Name">Наименование.</param>
/// <param name="CanOwnCoverage">Может ли тип владеть зоной обслуживания.</param>
/// <param name="CanReceiveFromDispatch">Может ли тип получать наряд напрямую.</param>
/// <param name="IsActive">Признак использования.</param>
public sealed record OrganizationTypeItem(
    string Code,
    string Name,
    bool CanOwnCoverage,
    bool CanReceiveFromDispatch,
    bool IsActive);

/// <summary>Категория инцидента в снимке справочника.</summary>
/// <param name="Code">Код категории.</param>
/// <param name="Name">Наименование.</param>
/// <param name="ParentCode">Код родительской категории.</param>
/// <param name="DefaultPriority">Приоритет по умолчанию.</param>
/// <param name="DuplicateWindowHours">Окно поиска дубликатов, часы.</param>
/// <param name="DuplicateRadiusMeters">Радиус поиска дубликатов, метры.</param>
/// <param name="IsActive">Признак использования.</param>
public sealed record CategoryItem(
    string Code,
    string Name,
    string? ParentCode,
    string DefaultPriority,
    int DuplicateWindowHours,
    int DuplicateRadiusMeters,
    bool IsActive);

/// <summary>Вид объекта в снимке справочника.</summary>
/// <param name="Code">Код вида.</param>
/// <param name="Name">Наименование.</param>
/// <param name="GeometryKind">Вид геометрии.</param>
/// <param name="CategoryGroup">Группа категорий.</param>
/// <param name="HasFloors">Применим ли атрибут этажности.</param>
/// <param name="HasLength">Применим ли атрибут протяжённости.</param>
/// <param name="IsActive">Признак использования.</param>
public sealed record AssetKindItem(
    string Code,
    string Name,
    string GeometryKind,
    string CategoryGroup,
    bool HasFloors,
    bool HasLength,
    bool IsActive);

/// <summary>Улица в снимке справочника.</summary>
/// <param name="Id">Идентификатор улицы.</param>
/// <param name="CityCode">Код города.</param>
/// <param name="Name">Краткое наименование.</param>
/// <param name="NameFull">Полное наименование.</param>
/// <param name="IsActive">Признак использования.</param>
/// <param name="CenterlineWkb">Осевая линия улицы в base64 EWKB; <c>null</c>, если не задана.</param>
public sealed record StreetItem(
    Guid Id,
    string CityCode,
    string Name,
    string? NameFull,
    bool IsActive,
    string? CenterlineWkb = null);

/// <summary>Объект инфраструктуры в снимке справочника.</summary>
/// <param name="Id">Идентификатор объекта.</param>
/// <param name="CityCode">Код города.</param>
/// <param name="AssetKindCode">Код вида объекта.</param>
/// <param name="ParentRefId">Мягкая ссылка на объект-контейнер.</param>
/// <param name="Name">Наименование.</param>
/// <param name="StreetId">Улица адресной привязки.</param>
/// <param name="LocationText">Текстовое описание расположения.</param>
/// <param name="Latitude">Широта представительной точки (для карточек и обратной совместимости).</param>
/// <param name="Longitude">Долгота представительной точки.</param>
/// <param name="IsActive">Признак использования.</param>
/// <param name="GeometryWkb">Геометрия объекта в base64 EWKB.</param>
/// <param name="Description">Описание объекта.</param>
/// <param name="LengthMeters">Протяжённость для линейных объектов, метры.</param>
/// <param name="AreaSqm">Площадь для площадных объектов, квадратные метры.</param>
/// <param name="Floors">Этажность.</param>
/// <param name="YearBuilt">Год постройки.</param>
public sealed record FacilityItem(
    Guid Id,
    string CityCode,
    string AssetKindCode,
    Guid? ParentRefId,
    string Name,
    Guid? StreetId,
    string? LocationText,
    double? Latitude,
    double? Longitude,
    bool IsActive,
    string? GeometryWkb = null,
    string? Description = null,
    decimal? LengthMeters = null,
    decimal? AreaSqm = null,
    int? Floors = null,
    int? YearBuilt = null);

/// <summary>Адрес объекта в снимке справочника.</summary>
/// <param name="FacilityId">Объект инфраструктуры.</param>
/// <param name="Street">Улица.</param>
/// <param name="House">Номер дома.</param>
/// <param name="Building">Корпус или строение.</param>
/// <param name="EntranceInfo">Информация о подъезде.</param>
/// <param name="PostalCode">Почтовый индекс.</param>
/// <param name="IsPrimary">Признак основного адреса.</param>
public sealed record FacilityAddressItem(
    Guid FacilityId,
    string Street,
    string House,
    string? Building,
    string? EntranceInfo,
    string? PostalCode,
    bool IsPrimary);

/// <summary>Ответственность организации за объект в снимке справочника.</summary>
/// <param name="FacilityId">Объект инфраструктуры.</param>
/// <param name="CategoryCode">Код категории инцидента.</param>
/// <param name="OrganizationId">Ответственная организация.</param>
/// <param name="Priority">Приоритет записи.</param>
/// <param name="ValidFrom">Начало действия.</param>
/// <param name="ValidTo">Окончание действия.</param>
public sealed record FacilityResponsibilityItem(
    Guid FacilityId,
    string CategoryCode,
    Guid OrganizationId,
    int Priority,
    DateTimeOffset ValidFrom,
    DateTimeOffset? ValidTo);

/// <summary>Зона обслуживания в снимке справочника.</summary>
/// <param name="Id">Идентификатор зоны.</param>
/// <param name="CityCode">Код города.</param>
/// <param name="OrganizationId">Организация, обслуживающая зону.</param>
/// <param name="Name">Наименование зоны.</param>
/// <param name="ShapeWkb">Геометрия зоны в base64 EWKB.</param>
/// <param name="Priority">Приоритет зоны: меньшее значение важнее.</param>
/// <param name="CoversAllCategories">Признак покрытия всех категорий.</param>
/// <param name="Categories">Категории зоны (отсортированы по коду).</param>
/// <param name="ValidFrom">Начало действия.</param>
/// <param name="ValidTo">Окончание действия; <c>null</c> — действует.</param>
public sealed record CoverageAreaItem(
    Guid Id,
    string CityCode,
    Guid OrganizationId,
    string Name,
    string? ShapeWkb,
    int Priority,
    bool CoversAllCategories,
    IReadOnlyList<string> Categories,
    DateTimeOffset ValidFrom,
    DateTimeOffset? ValidTo);

/// <summary>Сотрудник в снимке справочника.</summary>
/// <param name="Id">Идентификатор, совпадает с <c>entryUUID</c> в OpenLDAP.</param>
/// <param name="OrganizationId">Организация сотрудника.</param>
/// <param name="DisplayName">Отображаемое имя.</param>
/// <param name="Role">Роль: <c>Dispatcher</c>, <c>Worker</c>, <c>Foreman</c>, <c>Other</c>.</param>
/// <param name="CanBeLead">Может ли быть главным на задаче.</param>
/// <param name="Status">Состояние: <c>Active</c>, <c>Suspended</c>, <c>Dismissed</c>.</param>
public sealed record EmployeeItem(
    Guid Id,
    Guid OrganizationId,
    string DisplayName,
    string Role,
    bool CanBeLead,
    string Status);

/// <summary>Бригада в снимке справочника.</summary>
/// <param name="Id">Идентификатор бригады.</param>
/// <param name="OrganizationId">Организация.</param>
/// <param name="Name">Наименование.</param>
/// <param name="Kind">Вид бригады.</param>
/// <param name="ForemanUserId">Штатный бригадир.</param>
/// <param name="MemberCount">Заявленная численность.</param>
/// <param name="IsActive">Признак использования.</param>
public sealed record TeamItem(
    Guid Id,
    Guid OrganizationId,
    string Name,
    string Kind,
    Guid? ForemanUserId,
    int MemberCount,
    bool IsActive);

/// <summary>Участие сотрудника в бригаде в снимке справочника.</summary>
/// <param name="TeamId">Бригада.</param>
/// <param name="EmployeeId">Сотрудник.</param>
/// <param name="RoleInTeam">Роль в бригаде.</param>
/// <param name="IsActive">Признак участия.</param>
/// <param name="JoinedAt">Момент вступления.</param>
/// <param name="LeftAt">Момент выхода.</param>
public sealed record TeamMemberItem(
    Guid TeamId,
    Guid EmployeeId,
    string RoleInTeam,
    bool IsActive,
    DateTimeOffset JoinedAt,
    DateTimeOffset? LeftAt);

/// <summary>Норматив SLA в снимке справочника.</summary>
/// <param name="Id">Идентификатор норматива.</param>
/// <param name="CategoryCode">Код категории инцидента.</param>
/// <param name="CityCode">Код города.</param>
/// <param name="Priority">Приоритет.</param>
/// <param name="ReactionMinutes">Норматив реакции, минуты.</param>
/// <param name="ResolutionMinutes">Норматив устранения, минуты.</param>
/// <param name="IsActive">Признак действия.</param>
public sealed record SlaRuleItem(
    Guid Id,
    string CategoryCode,
    string CityCode,
    string Priority,
    int ReactionMinutes,
    int ResolutionMinutes,
    bool IsActive);
