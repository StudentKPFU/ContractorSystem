using MediatR;

namespace DispatchService.Application.WorkOrders;

/// <summary>Команда назначения наряда одному исполнителю.</summary>
/// <param name="WorkOrderId">Идентификатор наряда.</param>
/// <param name="ActorId">Сотрудник, выполняющий действие.</param>
/// <param name="OrganizationId">Организация из токена.</param>
/// <param name="ActorRole">Роль инициатора.</param>
/// <param name="WorkerId">Назначаемый исполнитель.</param>
/// <param name="CorrelationId">Идентификатор корреляции запроса.</param>
public sealed record AssignWorkOrderToWorkerCommand(
    Guid WorkOrderId,
    Guid ActorId,
    Guid OrganizationId,
    string ActorRole,
    Guid WorkerId,
    Guid CorrelationId) : IRequest<WorkOrderAssignmentResult>;

/// <summary>Команда назначения наряда части бригады с главным.</summary>
/// <param name="WorkOrderId">Идентификатор наряда.</param>
/// <param name="ActorId">Сотрудник, выполняющий действие.</param>
/// <param name="OrganizationId">Организация из токена.</param>
/// <param name="ActorRole">Роль инициатора.</param>
/// <param name="TeamId">Бригада.</param>
/// <param name="WorkerIds">Назначаемые исполнители, включая главного.</param>
/// <param name="LeadWorkerId">Главный назначенной группы.</param>
/// <param name="CorrelationId">Идентификатор корреляции запроса.</param>
public sealed record AssignWorkOrderToTeamMembersCommand(
    Guid WorkOrderId,
    Guid ActorId,
    Guid OrganizationId,
    string ActorRole,
    Guid TeamId,
    IReadOnlyList<Guid> WorkerIds,
    Guid LeadWorkerId,
    Guid CorrelationId) : IRequest<WorkOrderAssignmentResult>;

/// <summary>Команда назначения наряда всей бригаде.</summary>
/// <param name="WorkOrderId">Идентификатор наряда.</param>
/// <param name="ActorId">Сотрудник, выполняющий действие.</param>
/// <param name="OrganizationId">Организация из токена.</param>
/// <param name="ActorRole">Роль инициатора.</param>
/// <param name="TeamId">Бригада.</param>
/// <param name="CorrelationId">Идентификатор корреляции запроса.</param>
public sealed record AssignWorkOrderToWholeCrewCommand(
    Guid WorkOrderId,
    Guid ActorId,
    Guid OrganizationId,
    string ActorRole,
    Guid TeamId,
    Guid CorrelationId) : IRequest<WorkOrderAssignmentResult>;
