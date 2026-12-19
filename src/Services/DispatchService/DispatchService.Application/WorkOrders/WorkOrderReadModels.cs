using DispatchService.Domain.WorkOrders;

namespace DispatchService.Application.WorkOrders;

/// <summary>Область видимости списка нарядов.</summary>
public enum WorkOrderListScope
{
    /// <summary>Активные наряды: для Dispatcher/CityAdmin — все, кроме Closed; для Worker — активные назначения.</summary>
    Active,

    /// <summary>Наряды, требующие принятия организацией (только Dispatcher).</summary>
    Acceptance,

    /// <summary>Закрытые наряды; для Worker — завершённые назначения.</summary>
    History,

    /// <summary>Все доступные роли наряды.</summary>
    All,
}

/// <summary>Поле сортировки списка нарядов.</summary>
public enum WorkOrderListSort
{
    /// <summary>Срок реакции SLA.</summary>
    ReactionDeadline,

    /// <summary>Срок устранения SLA.</summary>
    ResolutionDeadline,

    /// <summary>Момент обновления.</summary>
    UpdatedAt,

    /// <summary>Момент создания.</summary>
    CreatedAt,

    /// <summary>Момент закрытия.</summary>
    ClosedAt,
}

/// <summary>Направление сортировки.</summary>
public enum WorkOrderListOrder
{
    /// <summary>По возрастанию.</summary>
    Asc,

    /// <summary>По убыванию.</summary>
    Desc,
}

/// <summary>Фильтр состояния текущего назначения.</summary>
public enum WorkOrderAssignmentFilter
{
    /// <summary>Нет активного или завершённого назначения.</summary>
    Unassigned,

    /// <summary>Есть активное назначение.</summary>
    Assigned,

    /// <summary>Есть завершённое назначение закрытого наряда.</summary>
    Completed,
}

/// <summary>Роль чтения, от имени которой выполняется запрос.</summary>
public enum WorkOrderActorRole
{
    /// <summary>Диспетчер организации.</summary>
    Dispatcher,

    /// <summary>Исполнитель или штатный бригадир.</summary>
    Worker,

    /// <summary>Администрация города.</summary>
    CityAdmin,
}

/// <summary>Контекст сотрудника для read-запросов.</summary>
/// <param name="UserId">Идентификатор сотрудника из токена.</param>
/// <param name="OrganizationId">Организация сотрудника; для CityAdmin может быть <c>null</c>.</param>
/// <param name="Role">Роль, в рамках которой читается список или карточка.</param>
public sealed record WorkOrderActor(
    Guid UserId,
    Guid? OrganizationId,
    WorkOrderActorRole Role);

/// <summary>Параметры list-запроса нарядов.</summary>
/// <param name="Scope">Область видимости.</param>
/// <param name="Statuses">Фильтр по статусам.</param>
/// <param name="CategoryCode">Фильтр по категории.</param>
/// <param name="CityCode">Фильтр по городу.</param>
/// <param name="Overdue">Фильтр по просрочке активного SLA.</param>
/// <param name="AssignmentState">Фильтр состояния назначения.</param>
/// <param name="WorkerId">Фильтр по исполнителю.</param>
/// <param name="TeamId">Фильтр по бригаде.</param>
/// <param name="CompletionStatus">Фильтр по последнему отчёту.</param>
/// <param name="CreatedFrom">Начало диапазона создания.</param>
/// <param name="CreatedTo">Конец диапазона создания.</param>
/// <param name="Search">Поиск по идентификаторам или адресу.</param>
/// <param name="ContractorId">Фильтр по организации (только CityAdmin).</param>
/// <param name="Page">Номер страницы, начиная с 1.</param>
/// <param name="PageSize">Размер страницы.</param>
/// <param name="Sort">Поле сортировки.</param>
/// <param name="Order">Направление сортировки.</param>
public sealed record WorkOrderListFilter(
    WorkOrderListScope? Scope,
    IReadOnlyCollection<WorkOrderStatus>? Statuses,
    string? CategoryCode,
    string? CityCode,
    bool? Overdue,
    WorkOrderAssignmentFilter? AssignmentState,
    Guid? WorkerId,
    Guid? TeamId,
    WorkCompletionStatus? CompletionStatus,
    DateTimeOffset? CreatedFrom,
    DateTimeOffset? CreatedTo,
    string? Search,
    Guid? ContractorId,
    int? Page,
    int? PageSize,
    WorkOrderListSort? Sort,
    WorkOrderListOrder? Order);

/// <summary>Страница списка.</summary>
/// <param name="Items">Элементы страницы.</param>
/// <param name="Page">Номер страницы.</param>
/// <param name="PageSize">Размер страницы.</param>
/// <param name="TotalCount">Всего элементов по фильтру.</param>
/// <param name="TotalPages">Всего страниц.</param>
public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

/// <summary>Элемент списка нарядов для Dispatcher/CityAdmin.</summary>
public sealed record WorkOrderListItem(
    Guid Id,
    Guid PrimaryIncidentId,
    string CategoryCode,
    string? AddressText,
    string? CityCode,
    string Status,
    string? Priority,
    WorkOrderSlaListItem? Sla,
    WorkOrderAssignmentListItem? Assignment,
    string? LatestCompletionStatus,
    Guid ContractorId,
    string? ContractorName,
    string? ManualReviewReason,
    string? CloseReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset AssignedAt,
    DateTimeOffset? ClosedAt,
    bool IsResidentComplaint = false);

/// <summary>Элемент списка собственных задач Worker/Foreman.</summary>
public sealed record MyWorkOrderListItem(
    Guid Id,
    Guid PrimaryIncidentId,
    string CategoryCode,
    string? AddressText,
    string Status,
    string? Priority,
    WorkOrderSlaListItem? Sla,
    string? MyRole,
    Guid? TeamId,
    DateTimeOffset AssignedAt,
    string? LatestCompletionStatus,
    string? CloseReason,
    DateTimeOffset? ClosedAt);

/// <summary>Сводка SLA в списке.</summary>
public sealed record WorkOrderSlaListItem(
    string? Priority,
    DateTimeOffset ReactionDeadline,
    DateTimeOffset ResolutionDeadline,
    DateTimeOffset? StoppedAt,
    string? StopReason,
    bool IsOverdue);

/// <summary>Сводка текущего/последнего назначения в списке Dispatcher/CityAdmin.</summary>
/// <param name="State">Состояние назначения.</param>
/// <param name="WorkerCount">Число назначенных исполнителей.</param>
/// <param name="LeadWorkerId">Главный назначенной группы.</param>
/// <param name="TeamId">Бригада, если назначение по бригаде.</param>
/// <param name="AssignedAt">Момент назначения.</param>
/// <param name="TeamName">Название бригады; заполняется read-запросом списка.</param>
/// <param name="WorkerNames">ФИО исполнителей; заполняется read-запросом списка.</param>
public sealed record WorkOrderAssignmentListItem(
    string State,
    int WorkerCount,
    Guid? LeadWorkerId,
    Guid? TeamId,
    DateTimeOffset AssignedAt,
    string? TeamName = null,
    IReadOnlyList<string>? WorkerNames = null);

/// <summary>Счётчики вкладок очереди нарядов Dispatcher.</summary>
/// <param name="Active">Наряды организации, кроме закрытых.</param>
/// <param name="Acceptance">Наряды в состоянии Assigned, ожидающие принятия.</param>
/// <param name="History">Закрытые наряды организации.</param>
/// <param name="All">Все наряды организации.</param>
public sealed record WorkOrderSummary(
    int Active,
    int Acceptance,
    int History,
    int All);
