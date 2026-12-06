namespace IncidentService.Api.Contracts;

/// <summary>
/// Ответ на регистрацию обращения.
/// </summary>
/// <param name="ReportId">Идентификатор обращения.</param>
/// <param name="IncidentId">Идентификатор инцидента.</param>
/// <param name="Status">Состояние инцидента.</param>
/// <param name="RegisteredAt">Момент регистрации.</param>
public sealed record RegisterReportResponse(
    Guid ReportId,
    Guid IncidentId,
    string Status,
    DateTimeOffset RegisteredAt);
