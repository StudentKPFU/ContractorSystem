using MediatR;

namespace DispatchService.Application.WorkOrders;

/// <summary>Команда принятия наряда.</summary>
/// <param name="WorkOrderId">Идентификатор наряда.</param>
/// <param name="ActorId">Сотрудник, выполняющий действие.</param>
/// <param name="OrganizationId">Организация из токена.</param>
/// <param name="ActorRole">Роль инициатора.</param>
/// <param name="CorrelationId">Идентификатор корреляции запроса.</param>
public sealed record AcceptWorkOrderCommand(
    Guid WorkOrderId,
    Guid ActorId,
    Guid OrganizationId,
    string ActorRole,
    Guid CorrelationId) : IRequest<WorkOrderStateResult>;

/// <summary>Команда отказа организации от наряда.</summary>
/// <param name="WorkOrderId">Идентификатор наряда.</param>
/// <param name="ActorId">Сотрудник, выполняющий действие.</param>
/// <param name="OrganizationId">Организация из токена.</param>
/// <param name="ActorRole">Роль инициатора.</param>
/// <param name="Reason">Причина отказа.</param>
/// <param name="CorrelationId">Идентификатор корреляции запроса.</param>
public sealed record RejectWorkOrderCommand(
    Guid WorkOrderId,
    Guid ActorId,
    Guid OrganizationId,
    string ActorRole,
    string Reason,
    Guid CorrelationId) : IRequest<WorkOrderStateResult>;
