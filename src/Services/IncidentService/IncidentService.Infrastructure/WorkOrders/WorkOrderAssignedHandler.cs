using Contracts.Events;
using Contracts.Events.WorkOrder;
using Contracts.Messaging.Kafka;
using IncidentService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IncidentService.Infrastructure.WorkOrders;

/// <summary>
/// Реакция на назначение наряда: инцидент переходит в <c>Assigned</c>.
/// </summary>
/// <remarks>
/// Транзакцией и <c>SaveChanges</c> владеет потребитель: обработчик только меняет состояние.
/// Неизвестный инцидент (например, чужой) пропускается молча — событие могло прийти
/// повторно или после удаления данных на стенде.
/// </remarks>
/// <param name="dbContext">Контекст базы Incident.</param>
public sealed class WorkOrderAssignedHandler(IncidentDbContext dbContext) : IEventHandler<WorkOrderAssignedV1>
{
    /// <inheritdoc />
    public async Task HandleAsync(EventEnvelope<WorkOrderAssignedV1> envelope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        var incident = await dbContext.Incidents
            .SingleOrDefaultAsync(item => item.Id == envelope.Payload.IncidentId, cancellationToken);

        if (incident is null)
        {
            return;
        }

        incident.AssignToWorkOrder(envelope.OccurredAt);
    }
}
