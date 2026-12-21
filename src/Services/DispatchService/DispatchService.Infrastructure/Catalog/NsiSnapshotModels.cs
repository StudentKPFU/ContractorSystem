namespace DispatchService.Infrastructure.Catalog;

/// <summary>Параметры последней опубликованной версии справочника.</summary>
/// <param name="Scope">Имя справочника.</param>
/// <param name="Version">Номер версии.</param>
/// <param name="Checksum">Контрольная сумма снимка.</param>
/// <param name="PublishedAt">Момент публикации.</param>
public sealed record NsiCatalogVersion(string Scope, long Version, string Checksum, DateTimeOffset PublishedAt);

/// <summary>Снимок справочника, полученный от NSI.</summary>
/// <param name="Scope">Имя справочника.</param>
/// <param name="Version">Номер версии.</param>
/// <param name="Checksum">Контрольная сумма снимка.</param>
/// <param name="PublishedAt">Момент публикации.</param>
/// <param name="Cities">Города.</param>
/// <param name="Organizations">Организации.</param>
/// <param name="Categories">Категории инцидентов.</param>
/// <param name="AssetKinds">Виды объектов.</param>
/// <param name="Streets">Улицы.</param>
/// <param name="Facilities">Объекты инфраструктуры.</param>
/// <param name="Addresses">Адреса объектов.</param>
/// <param name="Responsibilities">Ответственность за объекты.</param>
/// <param name="Employees">Сотрудники.</param>
/// <param name="Teams">Бригады.</param>
/// <param name="TeamMembers">Состав бригад.</param>
/// <param name="SlaRules">Нормативы SLA.</param>
public sealed record NsiSnapshot(
    string Scope,
    long Version,
    string Checksum,
    DateTimeOffset PublishedAt,
    IReadOnlyList<NsiCity> Cities,
    IReadOnlyList<NsiOrganization> Organizations,
    IReadOnlyList<NsiCategory> Categories,
    IReadOnlyList<NsiAssetKind> AssetKinds,
    IReadOnlyList<NsiStreet> Streets,
    IReadOnlyList<NsiFacility> Facilities,
    IReadOnlyList<NsiAddress> Addresses,
    IReadOnlyList<NsiResponsibility> Responsibilities,
    IReadOnlyList<NsiEmployee> Employees,
    IReadOnlyList<NsiTeam> Teams,
    IReadOnlyList<NsiTeamMember> TeamMembers,
    IReadOnlyList<NsiSlaRule> SlaRules)
{
    /// <summary>Типы организаций.</summary>
    public IReadOnlyList<NsiOrganizationType> OrganizationTypes { get; init; } = [];

    /// <summary>Зоны обслуживания организаций.</summary>
    public IReadOnlyList<NsiCoverageArea> CoverageAreas { get; init; } = [];

    /// <summary>Сколько всего строк в снимке.</summary>
    public int RowCount => Cities.Count
                           + Organizations.Count
                           + OrganizationTypes.Count
                           + Categories.Count
                           + AssetKinds.Count
                           + Streets.Count
                           + Facilities.Count
                           + Addresses.Count
                           + Responsibilities.Count
                           + CoverageAreas.Count
                           + Employees.Count
                           + Teams.Count
                           + TeamMembers.Count
                           + SlaRules.Count;
}

/// <summary>Город из снимка NSI.</summary>
/// <param name="Code">Код города.</param>
/// <param name="Name">Наименование.</param>
/// <param name="Timezone">Часовой пояс.</param>
/// <param name="IsActive">Признак использования.</param>
/// <param name="BoundaryWkb">Граница города в base64 EWKB; <c>null</c>, если не задана.</param>
public sealed record NsiCity(
    string Code,
    string Name,
    string Timezone,
    bool IsActive,
    string? BoundaryWkb = null);

/// <summary>Организация из снимка NSI.</summary>
/// <param name="Id">Идентификатор.</param>
/// <param name="Code">Читаемый код.</param>
/// <param name="CityCode">Код города.</param>
/// <param name="OrganizationTypeCode">Код типа организации.</param>
/// <param name="LegalName">Юридическое наименование.</param>
/// <param name="Status">Состояние.</param>
/// <param name="IsIndependentCrew">Признак независимой бригады.</param>
public sealed record NsiOrganization(
    Guid Id,
    string Code,
    string CityCode,
    string OrganizationTypeCode,
    string LegalName,
    string Status,
    bool IsIndependentCrew);

/// <summary>Тип организации из снимка NSI.</summary>
/// <param name="Code">Код типа.</param>
/// <param name="Name">Наименование.</param>
/// <param name="CanOwnCoverage">Может ли тип владеть зоной обслуживания.</param>
/// <param name="CanReceiveFromDispatch">Может ли тип получать наряд напрямую.</param>
/// <param name="IsActive">Признак использования.</param>
public sealed record NsiOrganizationType(
    string Code,
    string Name,
    bool CanOwnCoverage,
    bool CanReceiveFromDispatch,
    bool IsActive);

/// <summary>Категория инцидента из снимка NSI.</summary>
/// <param name="Code">Код категории.</param>
/// <param name="Name">Наименование.</param>
/// <param name="ParentCode">Код родительской категории.</param>
/// <param name="DefaultPriority">Приоритет по умолчанию.</param>
/// <param name="DuplicateWindowHours">Окно поиска дубликатов, часы.</param>
/// <param name="DuplicateRadiusMeters">Радиус поиска дубликатов, метры.</param>
/// <param name="IsActive">Признак использования.</param>
public sealed record NsiCategory(
    string Code,
    string Name,
    string? ParentCode,
    string DefaultPriority,
    int DuplicateWindowHours,
    int DuplicateRadiusMeters,
    bool IsActive);

/// <summary>Вид объекта из снимка NSI.</summary>
/// <param name="Code">Код вида.</param>
/// <param name="Name">Наименование.</param>
/// <param name="GeometryKind">Вид геометрии.</param>
/// <param name="CategoryGroup">Группа категорий.</param>
/// <param name="HasFloors">Применим ли атрибут этажности.</param>
/// <param name="HasLength">Применим ли атрибут протяжённости.</param>
/// <param name="IsActive">Признак использования.</param>
public sealed record NsiAssetKind(
    string Code,
    string Name,
    string GeometryKind,
    string CategoryGroup,
    bool HasFloors,
    bool HasLength,
    bool IsActive);

/// <summary>Улица из снимка NSI.</summary>
/// <param name="Id">Идентификатор улицы.</param>
/// <param name="CityCode">Код города.</param>
/// <param name="Name">Краткое наименование.</param>
/// <param name="NameFull">Полное наименование.</param>
/// <param name="IsActive">Признак использования.</param>
/// <param name="CenterlineWkb">Осевая линия улицы в base64 EWKB; <c>null</c>, если не задана.</param>
public sealed record NsiStreet(
    Guid Id,
    string CityCode,
    string Name,
    string? NameFull,
    bool IsActive,
    string? CenterlineWkb = null);

/// <summary>Объект инфраструктуры из снимка NSI.</summary>
/// <param name="Id">Идентификатор объекта.</param>
/// <param name="CityCode">Код города.</param>
/// <param name="AssetKindCode">Код вида объекта.</param>
/// <param name="ParentRefId">Мягкая ссылка на объект-контейнер.</param>
/// <param name="Name">Наименование.</param>
/// <param name="StreetId">Улица адресной привязки.</param>
/// <param name="LocationText">Описание расположения.</param>
/// <param name="Latitude">Широта представительной точки.</param>
/// <param name="Longitude">Долгота представительной точки.</param>
/// <param name="IsActive">Признак использования.</param>
/// <param name="GeometryWkb">Геометрия объекта в base64 EWKB.</param>
/// <param name="Description">Описание объекта.</param>
/// <param name="LengthMeters">Протяжённость, метры.</param>
/// <param name="AreaSqm">Площадь, квадратные метры.</param>
/// <param name="Floors">Этажность.</param>
/// <param name="YearBuilt">Год постройки.</param>
public sealed record NsiFacility(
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

/// <summary>Адрес объекта из снимка NSI.</summary>
/// <param name="FacilityId">Объект инфраструктуры.</param>
/// <param name="Street">Улица.</param>
/// <param name="House">Номер дома.</param>
/// <param name="Building">Корпус или строение.</param>
/// <param name="EntranceInfo">Информация о подъезде.</param>
/// <param name="PostalCode">Почтовый индекс.</param>
/// <param name="IsPrimary">Признак основного адреса.</param>
public sealed record NsiAddress(
    Guid FacilityId,
    string Street,
    string House,
    string? Building,
    string? EntranceInfo,
    string? PostalCode,
    bool IsPrimary);

/// <summary>Ответственность организации за объект из снимка NSI.</summary>
/// <param name="FacilityId">Объект инфраструктуры.</param>
/// <param name="CategoryCode">Код категории.</param>
/// <param name="OrganizationId">Ответственная организация.</param>
/// <param name="Priority">Приоритет записи.</param>
/// <param name="ValidFrom">Начало действия.</param>
/// <param name="ValidTo">Окончание действия.</param>
public sealed record NsiResponsibility(
    Guid FacilityId,
    string CategoryCode,
    Guid OrganizationId,
    int Priority,
    DateTimeOffset ValidFrom,
    DateTimeOffset? ValidTo);

/// <summary>Зона обслуживания из снимка NSI.</summary>
/// <param name="Id">Идентификатор зоны.</param>
/// <param name="CityCode">Код города.</param>
/// <param name="OrganizationId">Организация, обслуживающая зону.</param>
/// <param name="Name">Наименование зоны.</param>
/// <param name="ShapeWkb">Геометрия зоны в base64 EWKB.</param>
/// <param name="Priority">Приоритет зоны: меньшее значение важнее.</param>
/// <param name="CoversAllCategories">Признак покрытия всех категорий.</param>
/// <param name="Categories">Категории зоны.</param>
/// <param name="ValidFrom">Начало действия.</param>
/// <param name="ValidTo">Окончание действия; <c>null</c> — действует.</param>
public sealed record NsiCoverageArea(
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

/// <summary>Сотрудник из снимка NSI.</summary>
/// <param name="Id">Идентификатор сотрудника.</param>
/// <param name="OrganizationId">Организация.</param>
/// <param name="DisplayName">Отображаемое имя.</param>
/// <param name="Role">Роль.</param>
/// <param name="CanBeLead">Может ли быть главным на задаче.</param>
/// <param name="Status">Состояние.</param>
public sealed record NsiEmployee(
    Guid Id,
    Guid OrganizationId,
    string DisplayName,
    string Role,
    bool CanBeLead,
    string Status);

/// <summary>Бригада из снимка NSI.</summary>
/// <param name="Id">Идентификатор бригады.</param>
/// <param name="OrganizationId">Организация.</param>
/// <param name="Name">Наименование.</param>
/// <param name="Kind">Вид бригады.</param>
/// <param name="ForemanUserId">Штатный бригадир.</param>
/// <param name="MemberCount">Заявленная численность.</param>
/// <param name="IsActive">Признак использования.</param>
public sealed record NsiTeam(
    Guid Id,
    Guid OrganizationId,
    string Name,
    string Kind,
    Guid? ForemanUserId,
    int MemberCount,
    bool IsActive);

/// <summary>Участие сотрудника в бригаде из снимка NSI.</summary>
/// <param name="TeamId">Бригада.</param>
/// <param name="EmployeeId">Сотрудник.</param>
/// <param name="RoleInTeam">Роль в бригаде.</param>
/// <param name="IsActive">Признак участия.</param>
/// <param name="JoinedAt">Момент вступления.</param>
/// <param name="LeftAt">Момент выхода.</param>
public sealed record NsiTeamMember(
    Guid TeamId,
    Guid EmployeeId,
    string RoleInTeam,
    bool IsActive,
    DateTimeOffset JoinedAt,
    DateTimeOffset? LeftAt);

/// <summary>Норматив SLA из снимка NSI.</summary>
/// <param name="Id">Идентификатор норматива.</param>
/// <param name="CategoryCode">Код категории.</param>
/// <param name="CityCode">Код города.</param>
/// <param name="Priority">Приоритет.</param>
/// <param name="ReactionMinutes">Норматив реакции, минуты.</param>
/// <param name="ResolutionMinutes">Норматив устранения, минуты.</param>
/// <param name="IsActive">Признак действия.</param>
public sealed record NsiSlaRule(
    Guid Id,
    string CategoryCode,
    string CityCode,
    string Priority,
    int ReactionMinutes,
    int ResolutionMinutes,
    bool IsActive);
