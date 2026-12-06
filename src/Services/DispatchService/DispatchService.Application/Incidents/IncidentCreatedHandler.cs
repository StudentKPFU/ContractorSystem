using Contracts.Events;
using Contracts.Events.Incident;
using Contracts.Messaging.Kafka;
using DispatchService.Application.Options;
using DispatchService.Application.Persistence;
using DispatchService.Domain.WorkOrders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DispatchService.Application.Incidents;

/// <summary>
/// Обрабатывает <c>IncidentCreated</c>: создаёт наряд и связывает его с инцидентом.
/// </summary>
/// <remarks>
/// Транзакцией и коммитом владеет фоновый потребитель: обработчик только меняет состояние
/// через <see cref="IDispatchDbContext"/> и не вызывает <c>SaveChanges</c>. Дедупликацию
/// выполняет Inbox потребителя, поэтому повторная доставка не создаёт второй наряд.
/// STUB-16: определение дубликатов инцидентов не реализовано (N-13) — каждое событие создаёт наряд.
/// </remarks>
/// <param name="dbContext">Доступ к данным Dispatch.</param>
/// <param name="options">Настройки с организацией-заглушкой и версией проекции.</param>
/// <param name="logger">Логгер.</param>
public sealed class IncidentCreatedHandler(
    IDispatchDbContext dbContext,
    IOptions<DispatchOptions> options,
    ILogger<IncidentCreatedHandler> logger) : IEventHandler<IncidentCreatedV1>
{
    /// <inheritdoc />
    public Task HandleAsync(EventEnvelope<IncidentCreatedV1> envelope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        var incident = envelope.Payload;
        var settings = options.Value;
        var contractorId = settings.StubContractorId
            ?? throw new InvalidOperationException(
                "Не задан Dispatch:StubContractorId — организация-заглушка для назначения нарядов.");

        var now = TruncateToMicroseconds(DateTimeOffset.UtcNow);

        var workOrder = WorkOrder.Assign(
            primaryIncidentId: incident.IncidentId,
            categoryCode: incident.CategoryCode,
            assetId: incident.AssetId,
            latitude: incident.Latitude,
            longitude: incident.Longitude,
            contractorId: contractorId,
            projectionVersion: settings.StubProjectionVersion, // STUB-17
            now: now);

        var link = WorkOrderIncident.LinkPrimary(
            workOrderId: workOrder.Id,
            incidentId: incident.IncidentId,
            incidentCategory: incident.CategoryCode,
            incidentLatitude: incident.Latitude,
            incidentLongitude: incident.Longitude,
            incidentAssetId: incident.AssetId,
            incidentRegisteredAt: incident.RegisteredAt,
            now: now);

        dbContext.WorkOrders.Add(workOrder);
        dbContext.WorkOrderIncidents.Add(link);

        logger.LogInformation(
            "Инцидент {IncidentId} назначен наряду {WorkOrderId} организации {ContractorId}.",
            incident.IncidentId,
            workOrder.Id,
            contractorId);

        return Task.CompletedTask;
    }

    /// <summary>
    /// Обрезает время до микросекунд: PostgreSQL хранит <c>timestamptz</c> с точностью до
    /// микросекунды, и без обрезки значение из БД отличается от значения в памяти на тики.
    /// </summary>
    private static DateTimeOffset TruncateToMicroseconds(DateTimeOffset value)
        => new(value.Ticks - (value.Ticks % 10), value.Offset);
}
