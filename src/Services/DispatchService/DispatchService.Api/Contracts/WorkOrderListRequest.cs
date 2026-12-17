using DispatchService.Application.WorkOrders;
using DispatchService.Domain.WorkOrders;

namespace DispatchService.Api.Contracts;

/// <summary>Query-параметры списка нарядов.</summary>
public sealed class WorkOrderListRequest
{
    /// <summary>Область списка.</summary>
    public WorkOrderListScope? Scope { get; init; }

    /// <summary>Фильтр по статусам.</summary>
    public List<WorkOrderStatus>? Status { get; init; }

    /// <summary>Фильтр по категории.</summary>
    public string? CategoryCode { get; init; }

    /// <summary>Фильтр по городу.</summary>
    public string? CityCode { get; init; }

    /// <summary>Фильтр по просрочке активного SLA.</summary>
    public bool? Overdue { get; init; }

    /// <summary>Фильтр состояния назначения.</summary>
    public WorkOrderAssignmentFilter? AssignmentState { get; init; }

    /// <summary>Фильтр по сотруднику.</summary>
    public Guid? WorkerId { get; init; }

    /// <summary>Фильтр по бригаде.</summary>
    public Guid? TeamId { get; init; }

    /// <summary>Фильтр по последнему отчёту.</summary>
    public WorkCompletionStatus? CompletionStatus { get; init; }

    /// <summary>Начало диапазона создания.</summary>
    public DateTimeOffset? CreatedFrom { get; init; }

    /// <summary>Конец диапазона создания.</summary>
    public DateTimeOffset? CreatedTo { get; init; }

    /// <summary>Поиск по идентификаторам или адресу.</summary>
    public string? Search { get; init; }

    /// <summary>Фильтр по организации (только CityAdmin).</summary>
    public Guid? ContractorId { get; init; }

    /// <summary>Номер страницы.</summary>
    public int? Page { get; init; }

    /// <summary>Размер страницы.</summary>
    public int? PageSize { get; init; }

    /// <summary>Поле сортировки.</summary>
    public WorkOrderListSort? Sort { get; init; }

    /// <summary>Направление сортировки.</summary>
    public WorkOrderListOrder? Order { get; init; }
}
