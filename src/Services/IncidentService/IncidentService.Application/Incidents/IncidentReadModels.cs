using IncidentService.Domain.Incidents;

namespace IncidentService.Application.Incidents;

/// <summary>Страница списка.</summary>
/// <param name="Items">Элементы страницы.</param>
/// <param name="Page">Номер страницы.</param>
/// <param name="PageSize">Размер страницы.</param>
/// <param name="TotalCount">Всего элементов по фильтру.</param>
/// <param name="TotalPages">Всего страниц.</param>
public sealed record IncidentPage<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

/// <summary>Фильтры списка обращений жителя.</summary>
/// <param name="IncidentStatus">Статус связанного инцидента.</param>
/// <param name="Page">Номер страницы, начиная с 1.</param>
/// <param name="PageSize">Размер страницы.</param>
public sealed record ReportListFilter(
    IncidentStatus? IncidentStatus,
    int? Page,
    int? PageSize);

/// <summary>Фильтры списка инцидентов.</summary>
/// <param name="Status">Статус инцидента.</param>
/// <param name="WindowStatus">Состояние последнего окна подтверждения.</param>
/// <param name="CategoryCode">Код категории.</param>
/// <param name="ResidentId">Житель; доступен только CityAdmin.</param>
/// <param name="Page">Номер страницы, начиная с 1.</param>
/// <param name="PageSize">Размер страницы.</param>
public sealed record IncidentListFilter(
    IncidentStatus? Status,
    ComplaintWindowStatus? WindowStatus,
    string? CategoryCode,
    Guid? ResidentId,
    int? Page,
    int? PageSize);

/// <summary>Окно подтверждения в API.</summary>
/// <param name="Id">Идентификатор окна.</param>
/// <param name="SourceWorkOrderId">Наряд, закрытие которого открыло окно.</param>
/// <param name="Status">Состояние окна.</param>
/// <param name="OpenedAt">Момент открытия.</param>
/// <param name="ExpiresAt">Момент истечения.</param>
/// <param name="ClosedAt">Момент закрытия.</param>
public sealed record ComplaintWindowView(
    Guid Id,
    Guid SourceWorkOrderId,
    string Status,
    DateTimeOffset OpenedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? ClosedAt);

/// <summary>Решение жителя в API.</summary>
/// <param name="Id">Идентификатор решения.</param>
/// <param name="Decision">Значение решения.</param>
/// <param name="Comment">Комментарий к претензии.</param>
/// <param name="DecidedAt">Момент решения.</param>
public sealed record ResidentDecisionView(
    Guid Id,
    string Decision,
    string? Comment,
    DateTimeOffset DecidedAt);

/// <summary>Элемент списка обращений жителя.</summary>
/// <param name="ReportId">Идентификатор обращения.</param>
/// <param name="IncidentId">Идентификатор инцидента.</param>
/// <param name="CategoryCode">Код категории.</param>
/// <param name="AddressText">Адрес текстом.</param>
/// <param name="Status">Статус обращения.</param>
/// <param name="IncidentStatus">Статус инцидента.</param>
/// <param name="CreatedAt">Момент создания обращения.</param>
/// <param name="UpdatedAt">Момент последнего изменения инцидента.</param>
public sealed record ReportListItem(
    Guid ReportId,
    Guid IncidentId,
    string CategoryCode,
    string? AddressText,
    string Status,
    string IncidentStatus,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>Карточка обращения жителя.</summary>
/// <param name="ReportId">Идентификатор обращения.</param>
/// <param name="IncidentId">Идентификатор инцидента.</param>
/// <param name="CategoryCode">Код категории.</param>
/// <param name="Description">Описание проблемы.</param>
/// <param name="AddressText">Адрес текстом.</param>
/// <param name="AssetKindCode">Вид объекта.</param>
/// <param name="Latitude">Широта.</param>
/// <param name="Longitude">Долгота.</param>
/// <param name="AttachmentIds">Вложения обращения.</param>
/// <param name="Status">Статус обращения.</param>
/// <param name="CreatedAt">Момент создания.</param>
/// <param name="ValidatedAt">Момент валидации.</param>
/// <param name="Incident">Связанный инцидент.</param>
public sealed record ReportView(
    Guid ReportId,
    Guid IncidentId,
    string CategoryCode,
    string Description,
    string? AddressText,
    string? AssetKindCode,
    double Latitude,
    double Longitude,
    IReadOnlyList<Guid> AttachmentIds,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ValidatedAt,
    IncidentView Incident);

/// <summary>Элемент списка инцидентов.</summary>
/// <param name="IncidentId">Идентификатор инцидента.</param>
/// <param name="ReportId">Идентификатор обращения.</param>
/// <param name="CategoryCode">Код категории.</param>
/// <param name="AddressText">Адрес текстом.</param>
/// <param name="Status">Статус инцидента.</param>
/// <param name="CloseReason">Причина закрытия.</param>
/// <param name="RegisteredAt">Момент регистрации.</param>
/// <param name="UpdatedAt">Момент последнего изменения.</param>
/// <param name="ClosedAt">Момент закрытия.</param>
/// <param name="CurrentWindow">Последнее окно подтверждения.</param>
public sealed record IncidentListItem(
    Guid IncidentId,
    Guid ReportId,
    string CategoryCode,
    string? AddressText,
    string Status,
    string? CloseReason,
    DateTimeOffset RegisteredAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ClosedAt,
    ComplaintWindowView? CurrentWindow);

/// <summary>Карточка инцидента.</summary>
/// <param name="IncidentId">Идентификатор инцидента.</param>
/// <param name="ReportId">Идентификатор обращения.</param>
/// <param name="ResidentId">Житель-заявитель.</param>
/// <param name="CategoryCode">Код категории.</param>
/// <param name="Description">Описание проблемы.</param>
/// <param name="AddressText">Адрес текстом.</param>
/// <param name="AssetKindCode">Вид объекта.</param>
/// <param name="Latitude">Широта.</param>
/// <param name="Longitude">Долгота.</param>
/// <param name="Status">Статус инцидента.</param>
/// <param name="CloseReason">Причина закрытия.</param>
/// <param name="RegisteredAt">Момент регистрации.</param>
/// <param name="ResolvedAt">Момент принятия результата работ.</param>
/// <param name="ClosedAt">Момент закрытия.</param>
/// <param name="UpdatedAt">Момент последнего изменения.</param>
/// <param name="CurrentWindow">Последнее окно подтверждения.</param>
/// <param name="Decisions">История решений жителя.</param>
/// <param name="AttachmentIds">Вложения обращения.</param>
/// <param name="CloseComment">Комментарий к причине закрытия; для <c>AdminDecision</c> — обоснование решения мэрии.</param>
public sealed record IncidentView(
    Guid IncidentId,
    Guid ReportId,
    Guid ResidentId,
    string CategoryCode,
    string Description,
    string? AddressText,
    string? AssetKindCode,
    double Latitude,
    double Longitude,
    string Status,
    string? CloseReason,
    DateTimeOffset RegisteredAt,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset UpdatedAt,
    ComplaintWindowView? CurrentWindow,
    IReadOnlyList<ResidentDecisionView> Decisions,
    IReadOnlyList<Guid> AttachmentIds,
    string? CloseComment = null);

/// <summary>Краткое состояние результата для решения жителя.</summary>
/// <param name="IncidentId">Идентификатор инцидента.</param>
/// <param name="Status">Статус инцидента.</param>
/// <param name="CloseReason">Причина закрытия.</param>
/// <param name="ClosedAt">Момент закрытия.</param>
/// <param name="CurrentWindow">Последнее окно подтверждения.</param>
public sealed record IncidentResolutionView(
    Guid IncidentId,
    string Status,
    string? CloseReason,
    DateTimeOffset? ClosedAt,
    ComplaintWindowView? CurrentWindow);

/// <summary>Чтение обращений и инцидентов.</summary>
public interface IIncidentReadQuery
{
    /// <summary>Список обращений жителя.</summary>
    /// <param name="residentId">Владелец обращений.</param>
    /// <param name="filter">Фильтры и пагинация.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    Task<IncidentPage<ReportListItem>> GetResidentReportsAsync(
        Guid residentId,
        ReportListFilter filter,
        CancellationToken cancellationToken);

    /// <summary>Карточка обращения.</summary>
    /// <param name="reportId">Идентификатор обращения.</param>
    /// <param name="residentId">Житель; <c>null</c> для CityAdmin.</param>
    /// <param name="isCityAdmin">Читает ли пользователь с ролью CityAdmin.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    Task<ReportView?> GetReportAsync(
        Guid reportId,
        Guid? residentId,
        bool isCityAdmin,
        CancellationToken cancellationToken);

    /// <summary>Список инцидентов жителя.</summary>
    /// <param name="residentId">Владелец инцидентов.</param>
    /// <param name="filter">Фильтры и пагинация.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    Task<IncidentPage<IncidentListItem>> GetResidentIncidentsAsync(
        Guid residentId,
        IncidentListFilter filter,
        CancellationToken cancellationToken);

    /// <summary>Список всех инцидентов для CityAdmin.</summary>
    /// <param name="filter">Фильтры и пагинация.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    Task<IncidentPage<IncidentListItem>> GetCityIncidentsAsync(
        IncidentListFilter filter,
        CancellationToken cancellationToken);

    /// <summary>Карточка инцидента.</summary>
    /// <param name="incidentId">Идентификатор инцидента.</param>
    /// <param name="residentId">Житель; <c>null</c> для CityAdmin.</param>
    /// <param name="isCityAdmin">Читает ли пользователь с ролью CityAdmin.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    Task<IncidentView?> GetIncidentAsync(
        Guid incidentId,
        Guid? residentId,
        bool isCityAdmin,
        CancellationToken cancellationToken);

    /// <summary>Состояние окна и статус инцидента для экрана решения жителя.</summary>
    /// <param name="incidentId">Идентификатор инцидента.</param>
    /// <param name="residentId">Житель; <c>null</c> для CityAdmin.</param>
    /// <param name="isCityAdmin">Читает ли пользователь с ролью CityAdmin.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    Task<IncidentResolutionView?> GetResolutionAsync(
        Guid incidentId,
        Guid? residentId,
        bool isCityAdmin,
        CancellationToken cancellationToken);
}

/// <summary>Некорректные параметры чтения.</summary>
/// <param name="message">Описание ошибки.</param>
public sealed class IncidentQueryValidationException(string message) : Exception(message);
