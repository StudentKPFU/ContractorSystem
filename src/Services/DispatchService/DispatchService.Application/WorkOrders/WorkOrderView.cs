namespace DispatchService.Application.WorkOrders;

/// <summary>Карточка наряда для чтения через API.</summary>
/// <param name="Id">Идентификатор наряда.</param>
/// <param name="PrimaryIncidentId">Первый инцидент группы.</param>
/// <param name="CategoryCode">Код категории.</param>
/// <param name="CityCode">Код города объекта.</param>
/// <param name="AssetId">Объект инфраструктуры.</param>
/// <param name="Latitude">Широта.</param>
/// <param name="Longitude">Долгота.</param>
/// <param name="ContractorId">Ответственная организация.</param>
/// <param name="Status">Состояние наряда.</param>
/// <param name="ProjectionVersion">Версия каталога при назначении.</param>
/// <param name="AssignmentVersion">Версия назначения.</param>
/// <param name="AssignedAt">Момент назначения.</param>
/// <param name="CreatedAt">Момент создания.</param>
/// <param name="UpdatedAt">Момент последнего изменения.</param>
/// <param name="AcceptedAt">Момент принятия.</param>
/// <param name="AcceptedBy">Кто принял.</param>
/// <param name="RejectedAt">Момент отказа.</param>
/// <param name="RejectedBy">Кто отклонил.</param>
/// <param name="RejectionReason">Причина отказа.</param>
/// <param name="ManualReviewReason">Причина системного ручного разбора.</param>
/// <param name="ResolvedAt">Момент разрешения.</param>
/// <param name="ClosedAt">Момент закрытия.</param>
/// <param name="CloseReason">Причина закрытия.</param>
/// <param name="SlaInterval">Активный или последний интервал SLA.</param>
/// <param name="Assignment">Текущее назначение исполнителей, если оно уже создано.</param>
/// <param name="Completion">Последний отчёт о выполнении, если он уже отправлен.</param>
/// <param name="AddressText">Адрес инцидента — снимок наряда.</param>
/// <param name="ContractorName">Отображаемое название организации; заполняется read-запросом карточки.</param>
/// <param name="Complaint">Претензия, по которой создан наряд, если он является повторной работой.</param>
/// <param name="Assignments">Все назначения наряда (новые первыми) для истории карточки.</param>
/// <param name="Completions">Все отчёты о выполнении (новые первыми) для истории карточки.</param>
/// <param name="SlaIntervals">Все интервалы SLA по возрастанию номера.</param>
/// <param name="RoutedFacilityId">Объект инфраструктуры, выбранный маршрутизатором; <c>null</c> для зоны или ручного разбора.</param>
public sealed record WorkOrderView(
    Guid Id,
    Guid PrimaryIncidentId,
    string CategoryCode,
    string? CityCode,
    Guid? AssetId,
    double Latitude,
    double Longitude,
    Guid ContractorId,
    string Status,
    long ProjectionVersion,
    int AssignmentVersion,
    DateTimeOffset AssignedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? AcceptedAt,
    Guid? AcceptedBy,
    DateTimeOffset? RejectedAt,
    Guid? RejectedBy,
    string? RejectionReason,
    string? ManualReviewReason,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset? ClosedAt,
    string? CloseReason,
    SlaIntervalView? SlaInterval,
    WorkOrderAssignmentView? Assignment = null,
    WorkOrderCompletionView? Completion = null,
    string? AddressText = null,
    string? ContractorName = null,
    ResidentComplaintView? Complaint = null,
    IReadOnlyList<WorkOrderAssignmentView>? Assignments = null,
    IReadOnlyList<WorkOrderCompletionView>? Completions = null,
    IReadOnlyList<SlaIntervalView>? SlaIntervals = null,
    Guid? RoutedFacilityId = null);

/// <summary>Претензия жителя в карточке созданного по ней наряда.</summary>
/// <param name="Id">Идентификатор претензии.</param>
/// <param name="SourceWorkOrderId">Исходный закрытый наряд.</param>
/// <param name="Comment">Комментарий жителя.</param>
/// <param name="DecidedAt">Момент решения жителя.</param>
public sealed record ResidentComplaintView(
    Guid Id,
    Guid SourceWorkOrderId,
    string? Comment,
    DateTimeOffset DecidedAt);

/// <summary>Текущее назначение исполнителей в карточке наряда.</summary>
/// <param name="Id">Идентификатор назначения.</param>
/// <param name="Status">Состояние назначения.</param>
/// <param name="TargetKind">Способ назначения.</param>
/// <param name="TeamId">Бригада, если назначение выполнено по бригаде.</param>
/// <param name="AssignedAt">Момент назначения.</param>
/// <param name="TeamName">Отображаемое название бригады; заполняется read-запросом карточки.</param>
/// <param name="Workers">Назначенные исполнители и их роли.</param>
/// <param name="ClosedAt">Момент завершения или замены назначения.</param>
public sealed record WorkOrderAssignmentView(
    Guid Id,
    string Status,
    string TargetKind,
    Guid? TeamId,
    DateTimeOffset AssignedAt,
    IReadOnlyList<WorkOrderAssignmentWorkerView> Workers,
    string? TeamName = null,
    DateTimeOffset? ClosedAt = null);

/// <summary>Исполнитель в текущем назначении.</summary>
/// <param name="WorkerId">Идентификатор сотрудника.</param>
/// <param name="Role">Роль в назначении.</param>
/// <param name="DisplayName">Отображаемое имя; заполняется read-запросом карточки.</param>
public sealed record WorkOrderAssignmentWorkerView(
    Guid WorkerId,
    string Role,
    string? DisplayName = null);

/// <summary>Последний отчёт о выполнении в карточке наряда.</summary>
/// <param name="Id">Идентификатор отчёта.</param>
/// <param name="Status">Состояние отчёта.</param>
/// <param name="SubmittedBy">Кто отправил отчёт.</param>
/// <param name="LeadWorkerId">Главный/бригадир, если есть.</param>
/// <param name="AttachmentIds">Идентификаторы вложений.</param>
/// <param name="Note">Комментарий.</param>
/// <param name="SubmittedAt">Момент отправки.</param>
/// <param name="ReviewedBy">Кто проверил; заполняется W-10.</param>
/// <param name="RejectionComment">Комментарий отклонения; заполняется W-10.</param>
/// <param name="ReviewedAt">Момент проверки; заполняется W-10.</param>
/// <param name="SubmittedByName">ФИО отправившего отчёт; заполняется read-запросом карточки.</param>
/// <param name="LeadWorkerName">ФИО главного/бригадира; заполняется read-запросом карточки.</param>
/// <param name="ReviewedByName">ФИО проверившего; заполняется read-запросом карточки.</param>
public sealed record WorkOrderCompletionView(
    Guid Id,
    string Status,
    Guid SubmittedBy,
    Guid? LeadWorkerId,
    IReadOnlyList<Guid> AttachmentIds,
    string? Note,
    DateTimeOffset SubmittedAt,
    Guid? ReviewedBy,
    string? RejectionComment,
    DateTimeOffset? ReviewedAt,
    string? SubmittedByName = null,
    string? LeadWorkerName = null,
    string? ReviewedByName = null);

/// <summary>Интервал SLA в карточке наряда.</summary>
/// <param name="Id">Идентификатор интервала.</param>
/// <param name="IntervalIndex">Номер интервала.</param>
/// <param name="SlaRuleId">Идентификатор норматива.</param>
/// <param name="Priority">Приоритет.</param>
/// <param name="StartedAt">Момент запуска.</param>
/// <param name="ReactionDeadline">Срок реакции.</param>
/// <param name="ResolutionDeadline">Срок устранения.</param>
/// <param name="StoppedAt">Момент остановки.</param>
/// <param name="StopReason">Причина остановки.</param>
public sealed record SlaIntervalView(
    Guid Id,
    int IntervalIndex,
    Guid SlaRuleId,
    string Priority,
    DateTimeOffset StartedAt,
    DateTimeOffset ReactionDeadline,
    DateTimeOffset ResolutionDeadline,
    DateTimeOffset? StoppedAt,
    string? StopReason);
