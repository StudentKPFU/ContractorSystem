using NetTopologySuite.Geometries;

namespace DispatchService.Infrastructure.Projections;

/// <summary>
/// Состояние синхронизации одного справочника NSI: какая версия применена в проекциях.
/// </summary>
/// <remarks>
/// Таблица — источник истины для bootstrap при старте и периодического reconcile:
/// сравниваем сохранённую версию с версией NSI и синхронизируем только при расхождении.
/// </remarks>
public sealed class ProjectionState
{
    /// <summary>Имя справочника, см. <c>NsiCatalogScopes</c>.</summary>
    public string Scope { get; set; } = string.Empty;

    /// <summary>Применённая версия справочника.</summary>
    public long Version { get; set; }

    /// <summary>Контрольная сумма применённого снимка.</summary>
    public string Checksum { get; set; } = string.Empty;

    /// <summary>Момент синхронизации.</summary>
    public DateTimeOffset SyncedAt { get; set; }

    /// <summary>Сколько строк применено в этом справочнике.</summary>
    public int RowCount { get; set; }
}

/// <summary>Проекция города.</summary>
public sealed class CityProjection
{
    /// <summary>Код города.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Наименование.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Часовой пояс IANA.</summary>
    public string Timezone { get; set; } = string.Empty;

    /// <summary>Граница города (PostGIS, WGS84); необязательна.</summary>
    public Geometry? Boundary { get; set; }

    /// <summary>Признак использования.</summary>
    public bool IsActive { get; set; }
}

/// <summary>Проекция организации-подрядчика.</summary>
public sealed class OrganizationProjection
{
    /// <summary>Идентификатор из NSI (<c>entryUUID</c> организации).</summary>
    public Guid Id { get; set; }

    /// <summary>Читаемый код.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Код города.</summary>
    public string CityCode { get; set; } = string.Empty;

    /// <summary>Код типа организации.</summary>
    public string OrganizationTypeCode { get; set; } = string.Empty;

    /// <summary>Юридическое наименование.</summary>
    public string LegalName { get; set; } = string.Empty;

    /// <summary>Состояние организации.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Признак независимой бригады.</summary>
    public bool IsIndependentCrew { get; set; }
}

/// <summary>Проекция категории инцидента.</summary>
public sealed class CategoryProjection
{
    /// <summary>Код категории.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Наименование.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Код родительской категории.</summary>
    public string? ParentCode { get; set; }

    /// <summary>Приоритет по умолчанию.</summary>
    public string DefaultPriority { get; set; } = string.Empty;

    /// <summary>Окно поиска дубликатов, часы.</summary>
    public int DuplicateWindowHours { get; set; }

    /// <summary>Радиус поиска дубликатов, метры.</summary>
    public int DuplicateRadiusMeters { get; set; }

    /// <summary>Признак использования.</summary>
    public bool IsActive { get; set; }
}

/// <summary>Проекция вида объекта инфраструктуры.</summary>
public sealed class AssetKindProjection
{
    /// <summary>Код вида.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Наименование.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Вид геометрии.</summary>
    public string GeometryKind { get; set; } = string.Empty;

    /// <summary>Группа категорий.</summary>
    public string CategoryGroup { get; set; } = string.Empty;

    /// <summary>Применим ли атрибут этажности.</summary>
    public bool HasFloors { get; set; }

    /// <summary>Применим ли атрибут протяжённости.</summary>
    public bool HasLength { get; set; }

    /// <summary>Признак использования.</summary>
    public bool IsActive { get; set; }
}

/// <summary>Проекция улицы.</summary>
public sealed class StreetProjection
{
    /// <summary>Идентификатор улицы.</summary>
    public Guid Id { get; set; }

    /// <summary>Код города.</summary>
    public string CityCode { get; set; } = string.Empty;

    /// <summary>Краткое наименование.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Полное наименование.</summary>
    public string? NameFull { get; set; }

    /// <summary>Осевая линия улицы (PostGIS, WGS84); необязательна.</summary>
    public Geometry? Centerline { get; set; }

    /// <summary>Признак использования.</summary>
    public bool IsActive { get; set; }
}

/// <summary>Проекция объекта инфраструктуры.</summary>
public sealed class FacilityProjection
{
    /// <summary>Идентификатор объекта.</summary>
    public Guid Id { get; set; }

    /// <summary>Код города.</summary>
    public string CityCode { get; set; } = string.Empty;

    /// <summary>Код вида объекта.</summary>
    public string AssetKindCode { get; set; } = string.Empty;

    /// <summary>Мягкая ссылка на объект-контейнер.</summary>
    public Guid? ParentRefId { get; set; }

    /// <summary>Наименование.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Улица адресной привязки.</summary>
    public Guid? StreetId { get; set; }

    /// <summary>Текстовое описание расположения.</summary>
    public string? LocationText { get; set; }

    /// <summary>Широта представительной точки объекта (WGS84).</summary>
    public double? Latitude { get; set; }

    /// <summary>Долгота представительной точки объекта (WGS84).</summary>
    public double? Longitude { get; set; }

    /// <summary>Геометрия объекта в PostGIS: по ней маршрутизатор ищет объект рядом с обращением.</summary>
    public Geometry? Shape { get; set; }

    /// <summary>Описание объекта.</summary>
    public string? Description { get; set; }

    /// <summary>Протяжённость для линейных объектов, метры.</summary>
    public decimal? LengthMeters { get; set; }

    /// <summary>Площадь для площадных объектов, квадратные метры.</summary>
    public decimal? AreaSqm { get; set; }

    /// <summary>Этажность.</summary>
    public int? Floors { get; set; }

    /// <summary>Год постройки.</summary>
    public int? YearBuilt { get; set; }

    /// <summary>Признак использования.</summary>
    public bool IsActive { get; set; }
}

/// <summary>Проекция типа организации: флаг «может получать наряд».</summary>
public sealed class OrganizationTypeProjection
{
    /// <summary>Код типа.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Наименование.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Может ли тип владеть зоной обслуживания.</summary>
    public bool CanOwnCoverage { get; set; }

    /// <summary>Может ли тип получать наряд напрямую.</summary>
    public bool CanReceiveFromDispatch { get; set; }

    /// <summary>Признак использования.</summary>
    public bool IsActive { get; set; }
}

/// <summary>Проекция адреса объекта.</summary>
public sealed class FacilityAddressProjection
{
    /// <summary>Объект инфраструктуры.</summary>
    public Guid FacilityId { get; set; }

    /// <summary>Улица.</summary>
    public string Street { get; set; } = string.Empty;

    /// <summary>Номер дома.</summary>
    public string House { get; set; } = string.Empty;

    /// <summary>Корпус или строение; пустая строка, если не задан (часть ключа).</summary>
    public string Building { get; set; } = string.Empty;

    /// <summary>Информация о подъезде.</summary>
    public string? EntranceInfo { get; set; }

    /// <summary>Почтовый индекс.</summary>
    public string? PostalCode { get; set; }

    /// <summary>Признак основного адреса.</summary>
    public bool IsPrimary { get; set; }
}

/// <summary>Проекция ответственности организации за объект.</summary>
public sealed class FacilityResponsibilityProjection
{
    /// <summary>Объект инфраструктуры.</summary>
    public Guid FacilityId { get; set; }

    /// <summary>Код категории инцидента.</summary>
    public string CategoryCode { get; set; } = string.Empty;

    /// <summary>Начало действия записи: часть ключа, история ответственности хранится целиком.</summary>
    public DateTimeOffset ValidFrom { get; set; }

    /// <summary>Ответственная организация.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>Приоритет записи.</summary>
    public int Priority { get; set; }

    /// <summary>Окончание действия; <c>null</c> — ответственность действует.</summary>
    public DateTimeOffset? ValidTo { get; set; }
}

/// <summary>Проекция зоны обслуживания организации.</summary>
public sealed class CoverageAreaProjection
{
    /// <summary>Идентификатор зоны.</summary>
    public Guid Id { get; set; }

    /// <summary>Код города.</summary>
    public string CityCode { get; set; } = string.Empty;

    /// <summary>Организация, обслуживающая зону.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>Наименование зоны.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Геометрия зоны в PostGIS (WGS84): полигон или мультиполигон.</summary>
    public Geometry? Shape { get; set; }

    /// <summary>Приоритет зоны: меньшее значение важнее.</summary>
    public int Priority { get; set; }

    /// <summary>Признак покрытия всех категорий.</summary>
    public bool CoversAllCategories { get; set; }

    /// <summary>Начало действия.</summary>
    public DateTimeOffset ValidFrom { get; set; }

    /// <summary>Окончание действия; <c>null</c> — зона действует.</summary>
    public DateTimeOffset? ValidTo { get; set; }
}

/// <summary>Проекция категории зоны обслуживания.</summary>
public sealed class CoverageAreaCategoryProjection
{
    /// <summary>Зона обслуживания.</summary>
    public Guid CoverageAreaId { get; set; }

    /// <summary>Код категории инцидента.</summary>
    public string CategoryCode { get; set; } = string.Empty;
}

/// <summary>Проекция норматива SLA.</summary>
public sealed class SlaRuleProjection
{
    /// <summary>Идентификатор норматива.</summary>
    public Guid Id { get; set; }

    /// <summary>Код категории инцидента.</summary>
    public string CategoryCode { get; set; } = string.Empty;

    /// <summary>Код города.</summary>
    public string CityCode { get; set; } = string.Empty;

    /// <summary>Приоритет.</summary>
    public string Priority { get; set; } = string.Empty;

    /// <summary>Норматив реакции, минуты.</summary>
    public int ReactionMinutes { get; set; }

    /// <summary>Норматив устранения, минуты.</summary>
    public int ResolutionMinutes { get; set; }

    /// <summary>Признак действия.</summary>
    public bool IsActive { get; set; }
}

/// <summary>Проекция сотрудника.</summary>
public sealed class WorkerProjection
{
    /// <summary>Идентификатор сотрудника из NSI (<c>entryUUID</c>).</summary>
    public Guid Id { get; set; }

    /// <summary>Организация сотрудника.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>Отображаемое имя.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Роль сотрудника.</summary>
    public string Role { get; set; } = string.Empty;

    /// <summary>Может ли быть главным на задаче.</summary>
    public bool CanBeLead { get; set; }

    /// <summary>Состояние сотрудника.</summary>
    public string Status { get; set; } = string.Empty;
}

/// <summary>Проекция бригады.</summary>
public sealed class TeamProjection
{
    /// <summary>Идентификатор бригады.</summary>
    public Guid Id { get; set; }

    /// <summary>Организация бригады.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>Наименование.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Вид бригады.</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Штатный бригадир.</summary>
    public Guid? ForemanUserId { get; set; }

    /// <summary>Заявленная численность.</summary>
    public int MemberCount { get; set; }

    /// <summary>Признак использования.</summary>
    public bool IsActive { get; set; }
}

/// <summary>Проекция участия сотрудника в бригаде.</summary>
public sealed class TeamMemberProjection
{
    /// <summary>Бригада.</summary>
    public Guid TeamId { get; set; }

    /// <summary>Сотрудник.</summary>
    public Guid EmployeeId { get; set; }

    /// <summary>Роль в бригаде.</summary>
    public string RoleInTeam { get; set; } = string.Empty;

    /// <summary>Признак участия.</summary>
    public bool IsActive { get; set; }

    /// <summary>Момент вступления.</summary>
    public DateTimeOffset JoinedAt { get; set; }

    /// <summary>Момент выхода.</summary>
    public DateTimeOffset? LeftAt { get; set; }
}
