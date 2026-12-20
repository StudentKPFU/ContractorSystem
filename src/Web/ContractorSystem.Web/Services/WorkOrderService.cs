using System.Globalization;
using System.Text;

namespace ContractorSystem.Web.Services;

/// <summary>Чтение очереди, карточки и вариантов назначения нарядов диспетчера.</summary>
/// <param name="api">Клиент API шлюза.</param>
public sealed class WorkOrderService(ApiClient api)
{
    private const string WorkOrdersPath = "/api/dispatch/api/v1/work-orders";
    private const string MyWorkOrdersPath = "/api/dispatch/api/v1/me/work-orders";
    private const string AssignmentOptionsPath = "/api/dispatch/api/v1/assignment-options";

    /// <summary>Загружает страницу очереди нарядов.</summary>
    /// <param name="query">Параметры выборки.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Страница нарядов.</returns>
    public Task<PagedWorkOrders> GetListAsync(
        WorkOrderListQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var builder = new StringBuilder(WorkOrdersPath);
        var separator = '?';

        void Append(string name, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            builder.Append(separator).Append(name).Append('=').Append(Uri.EscapeDataString(value));
            separator = '&';
        }

        Append("scope", query.Scope);
        Append("categoryCode", query.CategoryCode);
        Append("assignmentState", query.AssignmentState);
        Append("search", query.Search);
        Append("sort", query.Sort);
        Append("order", query.Order);

        if (query.Statuses is { Count: > 0 })
        {
            foreach (var status in query.Statuses)
            {
                Append("status", status);
            }
        }

        if (query.Overdue is { } overdue)
        {
            Append("overdue", overdue ? "true" : "false");
        }

        if (query.Page is { } page)
        {
            Append("page", page.ToString(CultureInfo.InvariantCulture));
        }

        if (query.PageSize is { } pageSize)
        {
            Append("pageSize", pageSize.ToString(CultureInfo.InvariantCulture));
        }

        return api.GetAsync<PagedWorkOrders>(builder.ToString(), cancellationToken);
    }

    /// <summary>Загружает страницу собственных задач исполнителя.</summary>
    /// <param name="query">Параметры выборки.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Страница задач.</returns>
    public Task<PagedMyWorkOrders> GetMyListAsync(
        MyWorkOrderListQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var builder = new StringBuilder(MyWorkOrdersPath);
        var separator = '?';

        void Append(string name, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            builder.Append(separator).Append(name).Append('=').Append(Uri.EscapeDataString(value));
            separator = '&';
        }

        Append("scope", query.Scope);
        Append("categoryCode", query.CategoryCode);
        Append("search", query.Search);
        Append("sort", query.Sort);
        Append("order", query.Order);

        if (query.Statuses is { Count: > 0 })
        {
            foreach (var status in query.Statuses)
            {
                Append("status", status);
            }
        }

        if (query.Overdue is { } overdue)
        {
            Append("overdue", overdue ? "true" : "false");
        }

        if (query.Page is { } page)
        {
            Append("page", page.ToString(CultureInfo.InvariantCulture));
        }

        if (query.PageSize is { } pageSize)
        {
            Append("pageSize", pageSize.ToString(CultureInfo.InvariantCulture));
        }

        return api.GetAsync<PagedMyWorkOrders>(builder.ToString(), cancellationToken);
    }

    /// <summary>Загружает счётчики вкладок очереди.</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Счётчики активных, требующих принятия, закрытых и всех нарядов.</returns>
    public Task<WorkOrderSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
        => api.GetAsync<WorkOrderSummaryDto>($"{WorkOrdersPath}/summary", cancellationToken);

    /// <summary>Загружает карточку наряда.</summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Карточка наряда с историей.</returns>
    public Task<WorkOrderCardDto> GetCardAsync(
        Guid workOrderId,
        CancellationToken cancellationToken = default)
        => api.GetAsync<WorkOrderCardDto>($"{WorkOrdersPath}/{workOrderId}", cancellationToken);

    /// <summary>Загружает доступных исполнителей и бригады организации.</summary>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Варианты назначения.</returns>
    public Task<AssignmentOptionsDto> GetAssignmentOptionsAsync(CancellationToken cancellationToken = default)
        => api.GetAsync<AssignmentOptionsDto>(AssignmentOptionsPath, cancellationToken);
}

/// <summary>Параметры запроса очереди нарядов.</summary>
/// <param name="Scope">Область: active, acceptance, history, all.</param>
/// <param name="Statuses">Выбранные статусы.</param>
/// <param name="CategoryCode">Код категории.</param>
/// <param name="Overdue">Только просроченные.</param>
/// <param name="AssignmentState">Состояние назначения.</param>
/// <param name="Search">Поиск по идентификаторам или адресу.</param>
/// <param name="Sort">Поле сортировки.</param>
/// <param name="Order">Направление сортировки.</param>
/// <param name="Page">Номер страницы, начиная с 1.</param>
/// <param name="PageSize">Размер страницы.</param>
public sealed record WorkOrderListQuery(
    string Scope,
    IReadOnlyList<string>? Statuses = null,
    string? CategoryCode = null,
    bool? Overdue = null,
    string? AssignmentState = null,
    string? Search = null,
    string? Sort = null,
    string? Order = null,
    int? Page = null,
    int? PageSize = null);

/// <summary>Параметры запроса списка собственных задач исполнителя.</summary>
/// <param name="Scope">Область: active или history.</param>
/// <param name="Statuses">Выбранные статусы.</param>
/// <param name="CategoryCode">Код категории.</param>
/// <param name="Overdue">Только просроченные.</param>
/// <param name="Search">Поиск по идентификаторам или адресу.</param>
/// <param name="Sort">Поле сортировки.</param>
/// <param name="Order">Направление сортировки.</param>
/// <param name="Page">Номер страницы, начиная с 1.</param>
/// <param name="PageSize">Размер страницы.</param>
public sealed record MyWorkOrderListQuery(
    string Scope,
    IReadOnlyList<string>? Statuses = null,
    string? CategoryCode = null,
    bool? Overdue = null,
    string? Search = null,
    string? Sort = null,
    string? Order = null,
    int? Page = null,
    int? PageSize = null);
