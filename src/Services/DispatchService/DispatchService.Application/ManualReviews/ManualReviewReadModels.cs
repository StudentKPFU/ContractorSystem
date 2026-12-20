using DispatchService.Application.WorkOrders;
using DispatchService.Domain.Reviews;

namespace DispatchService.Application.ManualReviews;

/// <summary>Фильтр очереди ручных разборов.</summary>
/// <param name="Status">Состояние разбора; по умолчанию Open.</param>
/// <param name="Kind">Вид разбора.</param>
/// <param name="Page">Номер страницы, начиная с 1.</param>
/// <param name="PageSize">Размер страницы, от 1 до 100.</param>
public sealed record ManualReviewFilter(
    ManualReviewStatus? Status,
    ManualReviewKind? Kind,
    int? Page,
    int? PageSize);

/// <summary>Элемент очереди ручных разборов.</summary>
public sealed record ManualReviewListItem(
    Guid Id,
    Guid WorkOrderId,
    Guid IncidentId,
    string Kind,
    string Status,
    string Reason,
    string CategoryCode,
    string? AddressText,
    Guid ContractorId,
    DateTimeOffset CreatedAt,
    string? Decision,
    DateTimeOffset? DecidedAt);

/// <summary>Карточка ручного разбора для мэрии.</summary>
public sealed record ManualReviewView(
    Guid Id,
    Guid WorkOrderId,
    Guid IncidentId,
    string Kind,
    string Status,
    string Reason,
    string? ResidentComment,
    string CategoryCode,
    string? AddressText,
    Guid ContractorId,
    IReadOnlyList<Guid> IncidentIds,
    IReadOnlyList<string> AllowedDecisions,
    string? Decision,
    string? DecisionReason,
    Guid? NewContractorId,
    Guid? ResultWorkOrderId,
    Guid? DecidedBy,
    DateTimeOffset? DecidedAt,
    DateTimeOffset CreatedAt);

/// <summary>Чтение очереди и карточек ручных разборов.</summary>
public interface IManualReviewReadQuery
{
    /// <summary>Возвращает страницу очереди.</summary>
    Task<PagedResult<ManualReviewListItem>> GetListAsync(
        ManualReviewFilter filter,
        CancellationToken cancellationToken = default);

    /// <summary>Возвращает карточку разбора.</summary>
    Task<ManualReviewView> GetAsync(
        Guid manualReviewId,
        CancellationToken cancellationToken = default);
}
