namespace IncidentService.Application.Reports;

/// <summary>
/// Команда регистрации обращения.
/// </summary>
/// <param name="ResidentId">Житель, создающий обращение (из токена или заглушки).</param>
/// <param name="IdempotencyKey">Ключ идемпотентности запроса клиента.</param>
/// <param name="CorrelationId">Сквозной идентификатор обработки.</param>
/// <param name="CategoryCode">Код категории из справочника NSI.</param>
/// <param name="Description">Описание проблемы.</param>
/// <param name="AddressText">Адрес текстом, необязателен.</param>
/// <param name="Latitude">Широта.</param>
/// <param name="Longitude">Долгота.</param>
/// <param name="AttachmentIds">Идентификаторы файлов из File Storage.</param>
public sealed record RegisterReportCommand(
    Guid ResidentId,
    Guid IdempotencyKey,
    Guid CorrelationId,
    string CategoryCode,
    string Description,
    string? AddressText,
    double Latitude,
    double Longitude,
    IReadOnlyList<Guid> AttachmentIds,
    string? AssetKindCode = null);
