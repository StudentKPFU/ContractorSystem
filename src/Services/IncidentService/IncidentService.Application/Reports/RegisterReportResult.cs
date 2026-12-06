namespace IncidentService.Application.Reports;

/// <summary>
/// Результат регистрации обращения.
/// </summary>
/// <param name="ReportId">Идентификатор обращения.</param>
/// <param name="IncidentId">Идентификатор зарегистрированного инцидента.</param>
/// <param name="RegisteredAt">Момент регистрации инцидента.</param>
/// <param name="Created">
/// <c>true</c> — обращение создано этим запросом; <c>false</c> — повтор с тем же ключом
/// идемпотентности, вернулись существующие данные.
/// </param>
public sealed record RegisterReportResult(
    Guid ReportId,
    Guid IncidentId,
    DateTimeOffset RegisteredAt,
    bool Created);
