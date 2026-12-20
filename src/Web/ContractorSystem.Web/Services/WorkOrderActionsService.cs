namespace ContractorSystem.Web.Services;

/// <summary>Команды диспетчера по наряду: принятие, отклонение, назначение, проверка отчёта.</summary>
/// <param name="api">Клиент API шлюза.</param>
public sealed class WorkOrderActionsService(ApiClient api)
{
    private const string WorkOrdersPath = "/api/dispatch/api/v1/work-orders";

    /// <summary>Принимает наряд организацией.</summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Новое состояние наряда.</returns>
    public Task<WorkOrderStateResultDto> AcceptAsync(
        Guid workOrderId,
        CancellationToken cancellationToken = default)
        => api.PostAsync<WorkOrderStateResultDto>(
            $"{WorkOrdersPath}/{workOrderId}/accept",
            cancellationToken);

    /// <summary>Отклоняет наряд организацией с причиной.</summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="reason">Причина отказа.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Новое состояние наряда.</returns>
    public Task<WorkOrderStateResultDto> RejectAsync(
        Guid workOrderId,
        string reason,
        CancellationToken cancellationToken = default)
        => api.PostAsync<RejectWorkOrderRequest, WorkOrderStateResultDto>(
            $"{WorkOrdersPath}/{workOrderId}/reject",
            new RejectWorkOrderRequest(reason),
            cancellationToken: cancellationToken);

    /// <summary>Начинает работы по принятому наряду.</summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Новое состояние наряда.</returns>
    public Task<WorkOrderStateResultDto> StartWorkAsync(
        Guid workOrderId,
        CancellationToken cancellationToken = default)
        => api.PostAsync<WorkOrderStateResultDto>(
            $"{WorkOrdersPath}/{workOrderId}/start",
            cancellationToken);

    /// <summary>Отправляет отчёт о выполнении работ с вложениями.</summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="attachmentIds">Идентификаторы подтверждённых вложений.</param>
    /// <param name="note">Комментарий к отчёту.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат отправки отчёта.</returns>
    public Task<WorkOrderCompletionResultDto> SubmitCompletionAsync(
        Guid workOrderId,
        IReadOnlyList<Guid> attachmentIds,
        string? note,
        CancellationToken cancellationToken = default)
        => api.PostAsync<SubmitWorkCompletionRequest, WorkOrderCompletionResultDto>(
            $"{WorkOrdersPath}/{workOrderId}/completions",
            new SubmitWorkCompletionRequest(attachmentIds, note),
            cancellationToken: cancellationToken);

    /// <summary>Назначает или переназначает наряд одному исполнителю.</summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="workerId">Исполнитель.</param>
    /// <param name="reassign">Признак переназначения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат назначения.</returns>
    public Task<WorkOrderAssignmentResultDto> AssignToWorkerAsync(
        Guid workOrderId,
        Guid workerId,
        bool reassign,
        CancellationToken cancellationToken = default)
        => api.PostAsync<AssignWorkOrderToWorkerRequest, WorkOrderAssignmentResultDto>(
            AssignmentPath(workOrderId, reassign ? "assignments/reassign/worker" : "assignments/worker"),
            new AssignWorkOrderToWorkerRequest(workerId),
            cancellationToken: cancellationToken);

    /// <summary>Назначает или переназначает часть бригады с главным.</summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="teamId">Бригада.</param>
    /// <param name="workerIds">Выбранные участники, включая главного.</param>
    /// <param name="leadWorkerId">Главный назначенной группы.</param>
    /// <param name="reassign">Признак переназначения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат назначения.</returns>
    public Task<WorkOrderAssignmentResultDto> AssignToTeamMembersAsync(
        Guid workOrderId,
        Guid teamId,
        IReadOnlyList<Guid> workerIds,
        Guid leadWorkerId,
        bool reassign,
        CancellationToken cancellationToken = default)
        => api.PostAsync<AssignWorkOrderToTeamMembersRequest, WorkOrderAssignmentResultDto>(
            AssignmentPath(workOrderId, reassign ? "assignments/reassign/team-members" : "assignments/team-members"),
            new AssignWorkOrderToTeamMembersRequest(teamId, workerIds, leadWorkerId),
            cancellationToken: cancellationToken);

    /// <summary>Назначает или переназначает всю бригаду.</summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="teamId">Бригада.</param>
    /// <param name="reassign">Признак переназначения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат назначения.</returns>
    public Task<WorkOrderAssignmentResultDto> AssignToWholeCrewAsync(
        Guid workOrderId,
        Guid teamId,
        bool reassign,
        CancellationToken cancellationToken = default)
        => api.PostAsync<AssignWorkOrderToWholeCrewRequest, WorkOrderAssignmentResultDto>(
            AssignmentPath(workOrderId, reassign ? "assignments/reassign/whole-crew" : "assignments/whole-crew"),
            new AssignWorkOrderToWholeCrewRequest(teamId),
            cancellationToken: cancellationToken);

    /// <summary>Принимает отчёт о выполнении.</summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="completionId">Идентификатор отчёта.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат проверки.</returns>
    public Task<WorkOrderCompletionResultDto> AcceptCompletionAsync(
        Guid workOrderId,
        Guid completionId,
        CancellationToken cancellationToken = default)
        => api.PostAsync<WorkOrderCompletionResultDto>(
            $"{WorkOrdersPath}/{workOrderId}/completions/{completionId}/accept",
            cancellationToken);

    /// <summary>Отклоняет отчёт о выполнении с комментарием.</summary>
    /// <param name="workOrderId">Идентификатор наряда.</param>
    /// <param name="completionId">Идентификатор отчёта.</param>
    /// <param name="comment">Причина отклонения.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Результат проверки.</returns>
    public Task<WorkOrderCompletionResultDto> RejectCompletionAsync(
        Guid workOrderId,
        Guid completionId,
        string comment,
        CancellationToken cancellationToken = default)
        => api.PostAsync<RejectWorkCompletionRequest, WorkOrderCompletionResultDto>(
            $"{WorkOrdersPath}/{workOrderId}/completions/{completionId}/reject",
            new RejectWorkCompletionRequest(comment),
            cancellationToken: cancellationToken);

    private static string AssignmentPath(Guid workOrderId, string suffix)
        => $"{WorkOrdersPath}/{workOrderId}/{suffix}";
}
