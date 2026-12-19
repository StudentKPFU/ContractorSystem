namespace DispatchService.Application.Incidents;

/// <summary>
/// Снимок полей инцидента, по которым определяется дубликат.
/// </summary>
/// <param name="IncidentId">Идентификатор инцидента.</param>
/// <param name="CategoryCode">Код категории.</param>
/// <param name="AssetId">Объект инфраструктуры, если указан.</param>
/// <param name="Latitude">Широта места инцидента.</param>
/// <param name="Longitude">Долгота места инцидента.</param>
/// <param name="RegisteredAt">Момент регистрации инцидента.</param>
public sealed record IncidentSnapshot(
    Guid IncidentId,
    string CategoryCode,
    Guid? AssetId,
    double Latitude,
    double Longitude,
    DateTimeOffset RegisteredAt);
