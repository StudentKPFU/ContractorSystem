using MediatR;

namespace DispatchService.Application.WorkOrders;

/// <summary>Команда начала работ по наряду.</summary>
/// <param name="WorkOrderId">Идентификатор наряда.</param>
/// <param name="ActorId">Сотрудник, начинающий работы.</param>
/// <param name="OrganizationId">Организация из токена.</param>
/// <param name="ActorRole">Роль инициатора.</param>
/// <param name="CorrelationId">Идентификатор корреляции запроса.</param>
public sealed record StartWorkCommand(
    Guid WorkOrderId,
    Guid ActorId,
    Guid OrganizationId,
    string ActorRole,
    Guid CorrelationId) : IRequest<WorkOrderStateResult>;

/// <summary>Команда отправки отчёта о выполнении работ.</summary>
/// <param name="WorkOrderId">Идентификатор наряда.</param>
/// <param name="ActorId">Сотрудник, отправляющий отчёт.</param>
/// <param name="OrganizationId">Организация из токена.</param>
/// <param name="ActorRole">Роль инициатора.</param>
/// <param name="AttachmentIds">Идентификаторы вложений File Storage.</param>
/// <param name="Note">Комментарий к отчёту.</param>
/// <param name="CorrelationId">Идентификатор корреляции запроса.</param>
public sealed record SubmitWorkCompletionCommand(
    Guid WorkOrderId,
    Guid ActorId,
    Guid OrganizationId,
    string ActorRole,
    IReadOnlyCollection<Guid> AttachmentIds,
    string? Note,
    Guid CorrelationId) : IRequest<WorkOrderCompletionResult>;
