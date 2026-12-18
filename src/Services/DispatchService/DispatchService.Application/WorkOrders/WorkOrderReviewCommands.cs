using MediatR;

namespace DispatchService.Application.WorkOrders;

/// <summary>Команда принятия отчёта о выполнении.</summary>
/// <param name="WorkOrderId">Идентификатор наряда.</param>
/// <param name="CompletionId">Идентификатор проверяемого отчёта.</param>
/// <param name="ActorId">Диспетчер, принявший решение.</param>
/// <param name="OrganizationId">Организация из токена.</param>
/// <param name="ActorRole">Роль инициатора.</param>
/// <param name="CorrelationId">Идентификатор корреляции запроса.</param>
public sealed record AcceptWorkCompletionCommand(
    Guid WorkOrderId,
    Guid CompletionId,
    Guid ActorId,
    Guid OrganizationId,
    string ActorRole,
    Guid CorrelationId) : IRequest<WorkOrderCompletionResult>;

/// <summary>Команда отклонения отчёта о выполнении.</summary>
/// <param name="WorkOrderId">Идентификатор наряда.</param>
/// <param name="CompletionId">Идентификатор проверяемого отчёта.</param>
/// <param name="ActorId">Диспетчер, принявший решение.</param>
/// <param name="OrganizationId">Организация из токена.</param>
/// <param name="ActorRole">Роль инициатора.</param>
/// <param name="Comment">Причина отклонения.</param>
/// <param name="CorrelationId">Идентификатор корреляции запроса.</param>
public sealed record RejectWorkCompletionCommand(
    Guid WorkOrderId,
    Guid CompletionId,
    Guid ActorId,
    Guid OrganizationId,
    string ActorRole,
    string Comment,
    Guid CorrelationId) : IRequest<WorkOrderCompletionResult>;
