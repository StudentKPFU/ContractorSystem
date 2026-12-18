namespace DispatchService.Application.Routing;

/// <summary>
/// Результат маршрутизации инцидента: организация и объект, либо ручной разбор.
/// </summary>
/// <param name="IsRouted"><c>true</c>, если ответственную организацию удалось подобрать.</param>
/// <param name="ContractorId">Организация; заполнена только при успешной маршрутизации.</param>
/// <param name="FacilityId">Объект, по которому принято решение.</param>
/// <param name="ProjectionVersion">Версия каталога, по которой принято решение.</param>
/// <param name="Reason">Причина ручного разбора или пояснение к выбору.</param>
/// <param name="CityCode">Город объекта, по которому выполнена маршрутизация.</param>
public sealed record RoutingDecision(
    bool IsRouted,
    Guid? ContractorId,
    Guid? FacilityId,
    long ProjectionVersion,
    string Reason,
    string? CityCode = null);

/// <summary>
/// Подбирает ответственную организацию по координатам, категории и виду объекта.
/// </summary>
/// <remarks>
/// Маршрутизация идёт по локальным проекциям NSI (ADR-003): объект рядом с обращением,
/// его ответственность по категории и тип организации, которому разрешено получать наряд.
/// Если подходящего объекта в радиусе нет, решение — ручной разбор.
/// </remarks>
public interface IIncidentRoutingService
{
    /// <summary>Маршрутизирует инцидент по снимку его полей.</summary>
    /// <param name="categoryCode">Код категории.</param>
    /// <param name="assetKindCode">Вид объекта, выбранный жителем; необязателен.</param>
    /// <param name="latitude">Широта обращения.</param>
    /// <param name="longitude">Долгота обращения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    Task<RoutingDecision> RouteAsync(
        string categoryCode,
        string? assetKindCode,
        double latitude,
        double longitude,
        CancellationToken cancellationToken);
}
