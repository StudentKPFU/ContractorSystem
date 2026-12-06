namespace IncidentService.Application.Reports;

/// <summary>
/// Регистрирует обращение и инцидент и ставит событие <c>IncidentCreated</c> в Outbox.
/// </summary>
public interface IRegisterReportHandler
{
    /// <summary>
    /// Создаёт обращение и инцидент одной транзакцией.
    /// </summary>
    /// <param name="command">Команда регистрации.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Идентификаторы обращения и инцидента.</returns>
    /// <remarks>
    /// Повторный вызов с тем же <c>IdempotencyKey</c> того же жителя возвращает существующие
    /// идентификаторы и не публикует событие повторно.
    /// </remarks>
    Task<RegisterReportResult> HandleAsync(RegisterReportCommand command, CancellationToken cancellationToken);
}
