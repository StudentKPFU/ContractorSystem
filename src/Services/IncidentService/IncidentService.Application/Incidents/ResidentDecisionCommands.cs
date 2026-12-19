namespace IncidentService.Application.Incidents;

/// <summary>Ответ на решение жителя.</summary>
/// <param name="IncidentId">Идентификатор инцидента.</param>
/// <param name="Status">Новый статус инцидента.</param>
/// <param name="CloseReason">Причина закрытия, если инцидент закрыт.</param>
/// <param name="ClosedAt">Момент закрытия, если инцидент закрыт.</param>
/// <param name="CurrentWindow">Окно, в котором принято решение.</param>
public sealed record ResidentDecisionResult(
    Guid IncidentId,
    string Status,
    string? CloseReason,
    DateTimeOffset? ClosedAt,
    ComplaintWindowView CurrentWindow);

/// <summary>Обработка решений жителя по окну подтверждения.</summary>
public interface IResidentDecisionHandler
{
    /// <summary>Подтверждает устранение и закрывает инцидент.</summary>
    /// <param name="incidentId">Идентификатор инцидента.</param>
    /// <param name="residentId">Житель-владелец.</param>
    /// <param name="correlationId">Сквозная корреляция запроса.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    Task<ResidentDecisionResult> ConfirmAsync(
        Guid incidentId,
        Guid residentId,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    /// <summary>Фиксирует претензию и оставляет инцидент открытым для C-05/C-07.</summary>
    /// <param name="incidentId">Идентификатор инцидента.</param>
    /// <param name="residentId">Житель-владелец.</param>
    /// <param name="comment">Комментарий к претензии.</param>
    /// <param name="correlationId">Сквозная корреляция запроса.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    Task<ResidentDecisionResult> RejectAsync(
        Guid incidentId,
        Guid residentId,
        string comment,
        Guid correlationId,
        CancellationToken cancellationToken = default);
}

/// <summary>Инцидент не найден или не принадлежит жителю.</summary>
/// <param name="message">Описание ошибки.</param>
public sealed class IncidentNotFoundException(string message) : Exception(message);

/// <summary>Окно уже закрыто, истекло или находится в неподходящем состоянии.</summary>
/// <param name="message">Описание ошибки.</param>
public sealed class ResidentDecisionConflictException(string message) : Exception(message);
