using System.Globalization;
using System.Text;

namespace ContractorSystem.Web.Services;

/// <summary>Чтение очереди и карточек ручного разбора и принятие решений мэрии.</summary>
/// <param name="api">Клиент API шлюза.</param>
public sealed class ManualReviewService(ApiClient api)
{
    private const string ManualReviewsPath = "/api/dispatch/api/v1/city/manual-reviews";
    private const string CityWorkOrdersPath = "/api/dispatch/api/v1/city/work-orders";

    /// <summary>Загружает страницу очереди ручных разборов.</summary>
    /// <param name="query">Параметры выборки.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Страница ручных разборов.</returns>
    public Task<PagedManualReviews> GetListAsync(
        ManualReviewListQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var builder = new StringBuilder(ManualReviewsPath);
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

        Append("status", query.Status);
        Append("kind", query.Kind);

        if (query.Page is { } page)
        {
            Append("page", page.ToString(CultureInfo.InvariantCulture));
        }

        if (query.PageSize is { } pageSize)
        {
            Append("pageSize", pageSize.ToString(CultureInfo.InvariantCulture));
        }

        return api.GetAsync<PagedManualReviews>(builder.ToString(), cancellationToken);
    }

    /// <summary>Загружает карточку ручного разбора.</summary>
    /// <param name="manualReviewId">Идентификатор разбора.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Карточка ручного разбора.</returns>
    public Task<ManualReviewCardDto> GetCardAsync(
        Guid manualReviewId,
        CancellationToken cancellationToken = default)
        => api.GetAsync<ManualReviewCardDto>(
            $"{ManualReviewsPath}/{manualReviewId}",
            cancellationToken);

    /// <summary>Принимает решение мэрии по ручному разбору.</summary>
    /// <param name="manualReviewId">Идентификатор разбора.</param>
    /// <param name="decision">Решение.</param>
    /// <param name="reason">Обоснование.</param>
    /// <param name="newContractorId">Новая организация при переназначении.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат решения.</returns>
    public Task<ManualReviewDecisionResultDto> DecideAsync(
        Guid manualReviewId,
        string decision,
        string reason,
        Guid? newContractorId,
        CancellationToken cancellationToken = default)
        => api.PostAsync<DecideManualReviewRequest, ManualReviewDecisionResultDto>(
            $"{ManualReviewsPath}/{manualReviewId}/decide",
            new DecideManualReviewRequest(decision, reason, newContractorId),
            cancellationToken: cancellationToken);

    /// <summary>Загружает карточку наряда для администрации города.</summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Карточка наряда.</returns>
    public Task<WorkOrderCardDto> GetWorkOrderAsync(
        Guid workOrderId,
        CancellationToken cancellationToken = default)
        => api.GetAsync<WorkOrderCardDto>(
            $"{CityWorkOrdersPath}/{workOrderId}",
            cancellationToken);

    /// <summary>Загружает описание и вложения исходного обращения через Incident API (доступно CityAdmin).</summary>
    /// <param name="incidentId">Идентификатор инцидента.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Данные обращения жителя.</returns>
    public Task<IncidentDetailsDto> GetIncidentDetailsAsync(
        Guid incidentId,
        CancellationToken cancellationToken = default)
        => api.GetAsync<IncidentDetailsDto>(
            $"/api/incident/api/v1/incidents/{incidentId}",
            cancellationToken);
}

/// <summary>Параметры запроса очереди ручных разборов.</summary>
/// <param name="Status">Состояние разбора: Open или Decided; по умолчанию Open.</param>
/// <param name="Kind">Вид разбора.</param>
/// <param name="Page">Номер страницы, начиная с 1.</param>
/// <param name="PageSize">Размер страницы.</param>
public sealed record ManualReviewListQuery(
    string? Status = null,
    string? Kind = null,
    int? Page = null,
    int? PageSize = null);
