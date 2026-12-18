using MediatR;

namespace DispatchService.Application.WorkOrders;

/// <summary>Команда переназначения наряда другому исполнителю.</summary>
/// <param name="WorkOrderId">Идентификатор наряда.</param>
/// <param name="ActorId">Сотрудник, выполняющий действие.</param>
/// <param name="OrganizationId">Организация из токена.</param>
/// <param name="ActorRole">Роль инициатора.</param>
/// <param name="WorkerId">Новый исполнитель.</param>
/// <param name="CorrelationId">Идентификатор корреляции запроса.</param>
public sealed record ReassignWorkOrderToWorkerCommand(
    Guid WorkOrderId,
    Guid ActorId,
    Guid OrganizationId,
    string ActorRole,
    Guid WorkerId,
    Guid CorrelationId) : IRequest<WorkOrderAssignmentResult>;

/// <summary>Команда переназначения наряда на часть бригады с новым главным.</summary>
/// <param name="WorkOrderId">Идентификатор наряда.</param>
/// <param name="ActorId">Сотрудник, выполняющий действие.</param>
/// <param name="OrganizationId">Организация из токена.</param>
/// <param name="ActorRole">Роль инициатора.</param>
/// <param name="TeamId">Бригада.</param>
/// <param name="WorkerIds">Новый состав, включая главного.</param>
/// <param name="LeadWorkerId">Новый главный.</param>
/// <param name="CorrelationId">Идентификатор корреляции запроса.</param>
public sealed record ReassignWorkOrderToTeamMembersCommand(
    Guid WorkOrderId,
    Guid ActorId,
    Guid OrganizationId,
    string ActorRole,
    Guid TeamId,
    IReadOnlyList<Guid> WorkerIds,
    Guid LeadWorkerId,
    Guid CorrelationId) : IRequest<WorkOrderAssignmentResult>;

/// <summary>Команда переназначения наряда на всю бригаду.</summary>
/// <param name="WorkOrderId">Идентификатор наряда.</param>
/// <param name="ActorId">Сотрудник, выполняющий действие.</param>
/// <param name="OrganizationId">Организация из токена.</param>
/// <param name="ActorRole">Роль инициатора.</param>
/// <param name="TeamId">Новая бригада.</param>
/// <param name="CorrelationId">Идентификатор корреляции запроса.</param>
public sealed record ReassignWorkOrderToWholeCrewCommand(
    Guid WorkOrderId,
    Guid ActorId,
    Guid OrganizationId,
    string ActorRole,
    Guid TeamId,
    Guid CorrelationId) : IRequest<WorkOrderAssignmentResult>;
