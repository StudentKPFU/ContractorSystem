namespace DispatchService.Domain.WorkOrders;

/// <summary>
/// Наряд на устранение инцидента, назначенный ответственной организации.
/// </summary>
/// <remarks>
/// Создаётся методом <see cref="Assign"/> при маршрутизации. Поля категории, координат и объекта —
/// снимок на момент назначения: справочники и инцидент могут измениться, наряд должен остаться
/// воспроизводимым. Об инциденте как о сущности наряд не знает (ADR-006).
/// </remarks>
public sealed class WorkOrder
{
    private readonly List<SlaInterval> _slaIntervals = [];
    private readonly List<WorkOrderAssignment> _assignments = [];
    private readonly List<WorkCompletion> _completions = [];

    private WorkOrder()
    {
        // Для EF Core: материализация сущности из БД.
    }

    /// <summary>Идентификатор наряда.</summary>
    public Guid Id { get; private set; }

    /// <summary>Первый инцидент группы. Без внешнего ключа: инцидент живёт в другой базе.</summary>
    public Guid PrimaryIncidentId { get; private set; }

    /// <summary>Объект инфраструктуры, по которому маршрутизатор выбрал организацию; необязателен.</summary>
    public Guid? RoutedFacilityId { get; private set; }

    /// <summary>Код категории из справочника NSI — снимок на момент назначения.</summary>
    public string CategoryCode { get; private set; } = string.Empty;

    /// <summary>Код города объекта из NSI — снимок на момент назначения.</summary>
    public string? CityCode { get; private set; }

    /// <summary>Объект инфраструктуры из NSI — снимок, необязателен.</summary>
    public Guid? AssetId { get; private set; }

    /// <summary>Адрес инцидента — снимок на момент создания наряда.</summary>
    public string? AddressText { get; private set; }

    /// <summary>Широта — снимок.</summary>
    public double Latitude { get; private set; }

    /// <summary>Долгота — снимок.</summary>
    public double Longitude { get; private set; }

    /// <summary>Ответственная организация.</summary>
    public Guid ContractorId { get; private set; }

    /// <summary>Состояние наряда.</summary>
    public WorkOrderStatus Status { get; private set; }

    /// <summary>Версия каталога, по которой принято решение о назначении.</summary>
    public long ProjectionVersion { get; private set; }

    /// <summary>Версия назначения: увеличивается при переназначении.</summary>
    public int AssignmentVersion { get; private set; }

    /// <summary>Версия строки для оптимистической конкурентности.</summary>
    public long Version { get; private set; }

    /// <summary>Момент создания.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Момент последнего изменения.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Момент назначения организации.</summary>
    public DateTimeOffset AssignedAt { get; private set; }

    /// <summary>Момент принятия наряда организацией.</summary>
    public DateTimeOffset? AcceptedAt { get; private set; }

    /// <summary>Сотрудник, принявший наряд.</summary>
    public Guid? AcceptedBy { get; private set; }

    /// <summary>Момент отказа организации от наряда.</summary>
    public DateTimeOffset? RejectedAt { get; private set; }

    /// <summary>Сотрудник, отклонивший наряд.</summary>
    public Guid? RejectedBy { get; private set; }

    /// <summary>Причина отказа организации.</summary>
    public string? RejectionReason { get; private set; }

    /// <summary>Причина системного ручного разбора: нет организации, города или SLA-правила.</summary>
    public string? ManualReviewReason { get; private set; }

    /// <summary>
    /// Претензия, в ответ на которую создан наряд; <c>null</c> для обычного назначения.
    /// </summary>
    public Guid? SourceComplaintId { get; private set; }

    /// <summary>Момент перехода наряда в Resolved.</summary>
    public DateTimeOffset? ResolvedAt { get; private set; }

    /// <summary>Момент окончательного закрытия наряда.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>Причина окончательного закрытия наряда.</summary>
    public WorkOrderCloseReason? CloseReason { get; private set; }

    /// <summary>Интервалы SLA наряда.</summary>
    public IReadOnlyCollection<SlaInterval> SlaIntervals => _slaIntervals;

    /// <summary>Назначения исполнителей внутри организации.</summary>
    public IReadOnlyCollection<WorkOrderAssignment> Assignments => _assignments;

    /// <summary>Отчёты о выполнении работ.</summary>
    public IReadOnlyCollection<WorkCompletion> Completions => _completions;

    /// <summary>Текущий активный интервал SLA; <c>null</c>, если SLA не запущен.</summary>
    public SlaInterval? ActiveSlaInterval => _slaIntervals.SingleOrDefault(interval => interval.IsActive);

    /// <summary>
    /// Текущее назначение исполнителей: активное, а для закрытого наряда — последнее завершённое.
    /// </summary>
    public WorkOrderAssignment? CurrentAssignment
    {
        get
        {
            var active = _assignments.SingleOrDefault(assignment => assignment.IsActive);
            if (active is not null)
            {
                return active;
            }

            if (Status != WorkOrderStatus.Closed)
            {
                return null;
            }

            return _assignments
                .Where(assignment => assignment.Status == WorkOrderAssignmentStatus.Completed)
                .OrderByDescending(assignment => assignment.ClosedAt)
                .ThenByDescending(assignment => assignment.Id)
                .FirstOrDefault();
        }
    }

    /// <summary>Последний отправленный отчёт о выполнении; <c>null</c>, если отчётов нет.</summary>
    public WorkCompletion? LatestCompletion => _completions
        .OrderByDescending(completion => completion.SubmittedAt)
        .ThenByDescending(completion => completion.Id)
        .FirstOrDefault();

    /// <summary>
    /// Принимает наряд организацией.
    /// </summary>
    /// <param name="acceptedBy">Сотрудник, принявший наряд.</param>
    /// <param name="now">Момент принятия.</param>
    /// <exception cref="InvalidOperationException">Наряд не находится в состоянии Assigned или у него нет SLA.</exception>
    public void Accept(Guid acceptedBy, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(acceptedBy, Guid.Empty);

        if (Status != WorkOrderStatus.Assigned)
        {
            throw new InvalidOperationException(
                $"Принять наряд в состоянии {Status} нельзя.");
        }

        if (ActiveSlaInterval is null)
        {
            throw new InvalidOperationException(
                $"У назначенного наряда {Id} отсутствует активный интервал SLA.");
        }

        ActiveSlaInterval.MarkReactionMet(now);
        Status = WorkOrderStatus.Accepted;
        AcceptedAt = now;
        AcceptedBy = acceptedBy;
        Touch(now);
    }

    /// <summary>
    /// Начинает работы по принятому наряду.
    /// </summary>
    /// <param name="now">Момент начала работ.</param>
    /// <exception cref="InvalidOperationException">
    /// Наряд не в состоянии Accepted или не имеет активного назначения исполнителей.
    /// </exception>
    public void StartWork(DateTimeOffset now)
    {
        if (Status != WorkOrderStatus.Accepted)
        {
            throw new InvalidOperationException(
                $"Начать работы в состоянии {Status} нельзя.");
        }

        if (CurrentAssignment is null)
        {
            throw new InvalidOperationException(
                $"У наряда {Id} нет активного назначения исполнителей.");
        }

        Status = WorkOrderStatus.InProgress;
        Touch(now);
    }

    /// <summary>
    /// Отклоняет наряд организацией и переводит его в ручной разбор.
    /// </summary>
    /// <param name="rejectedBy">Сотрудник, отклонивший наряд.</param>
    /// <param name="reason">Причина отказа.</param>
    /// <param name="now">Момент отказа.</param>
    /// <exception cref="InvalidOperationException">Наряд не находится в состоянии Assigned или у него нет SLA.</exception>
    public void RejectByContractor(Guid rejectedBy, string reason, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(rejectedBy, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (Status != WorkOrderStatus.Assigned)
        {
            throw new InvalidOperationException(
                $"Отклонить наряд в состоянии {Status} нельзя.");
        }

        var interval = ActiveSlaInterval
            ?? throw new InvalidOperationException(
                $"У назначенного наряда {Id} отсутствует активный интервал SLA.");

        interval.Stop(SlaStopReason.ManualReview, now);

        Status = WorkOrderStatus.ManualReview;
        RejectedAt = now;
        RejectedBy = rejectedBy;
        RejectionReason = reason;
        Touch(now);
    }

    /// <summary>
    /// Возвращает наряд из ручного разбора в работу с новым интервалом SLA.
    /// </summary>
    /// <param name="plan">Норматив нового интервала.</param>
    /// <param name="triggerEventId">Событие, по которому открыт интервал.</param>
    /// <param name="now">Момент возврата к работам.</param>
    /// <exception cref="InvalidOperationException">Наряд не в ручном разборе или уже имеет активный SLA.</exception>
    public SlaInterval ReturnToWorkAfterManualReview(SlaPlan plan, Guid triggerEventId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentOutOfRangeException.ThrowIfEqual(triggerEventId, Guid.Empty);

        if (Status != WorkOrderStatus.ManualReview)
        {
            throw new InvalidOperationException(
                $"Вернуть в работу после разбора наряд в состоянии {Status} нельзя.");
        }

        if (ActiveSlaInterval is not null)
        {
            throw new InvalidOperationException($"У наряда {Id} уже есть активный интервал SLA.");
        }

        var nextIndex = _slaIntervals.Count == 0
            ? 1
            : _slaIntervals.Max(interval => interval.IntervalIndex) + 1;

        var interval = SlaInterval.Start(
            workOrderId: Id,
            intervalIndex: nextIndex,
            plan: plan,
            triggerEventId: triggerEventId,
            startedAt: now);
        _slaIntervals.Add(interval);

        Status = WorkOrderStatus.Assigned;
        AssignedAt = now;
        RejectedAt = null;
        RejectedBy = null;
        RejectionReason = null;
        ManualReviewReason = null;
        Touch(now);
        return interval;
    }

    /// <summary>
    /// Добавляет первичное назначение исполнителей.
    /// </summary>
    /// <param name="assignment">Назначение, относящееся к этому наряду и его организации.</param>
    /// <param name="now">Момент назначения.</param>
    /// <param name="addressText">Адрес инцидента, если известен.</param>
    /// <exception cref="ArgumentException">Назначение относится к другому наряду или организации.</exception>
    /// <exception cref="InvalidOperationException">Наряд не в состоянии Accepted или уже имеет активное назначение.</exception>
    public void AssignWorkers(WorkOrderAssignment assignment, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(assignment);

        if (assignment.WorkOrderId != Id)
        {
            throw new ArgumentException("Назначение относится к другому наряду.", nameof(assignment));
        }

        if (assignment.ContractorId != ContractorId)
        {
            throw new ArgumentException("Назначение относится к другой организации.", nameof(assignment));
        }

        if (Status != WorkOrderStatus.Accepted)
        {
            throw new InvalidOperationException(
                $"Назначить исполнителей в состоянии {Status} нельзя.");
        }

        if (_assignments.Any(item => item.IsActive))
        {
            throw new InvalidOperationException(
                $"У наряда {Id} уже есть активное назначение исполнителей.");
        }

        _assignments.Add(assignment);
        Touch(now);
    }

    /// <summary>
    /// Снимает текущее активное назначение исполнителей перед переназначением.
    /// </summary>
    /// <param name="now">Момент переназначения.</param>
    /// <returns>Назначение, переведённое в <see cref="WorkOrderAssignmentStatus.Superseded"/>.</returns>
    /// <exception cref="InvalidOperationException">
    /// Наряд не в состоянии Accepted/InProgress или у него нет активного назначения.
    /// </exception>
    public WorkOrderAssignment SupersedeCurrentAssignment(DateTimeOffset now)
    {
        EnsureCanReassign();

        var current = CurrentAssignment
            ?? throw new InvalidOperationException(
                $"У наряда {Id} нет активного назначения исполнителей.");

        current.Supersede(now);
        Touch(now);

        return current;
    }

    /// <summary>
    /// Добавляет новое назначение после снятия предыдущего.
    /// </summary>
    /// <param name="assignment">Новое активное назначение.</param>
    /// <exception cref="ArgumentException">Назначение относится к другому наряду или организации.</exception>
    /// <exception cref="InvalidOperationException">
    /// Наряд не в состоянии Accepted/InProgress, уже имеет активное назначение
    /// или у него нет истории назначений.
    /// </exception>
    public void AddReplacementAssignment(WorkOrderAssignment assignment)
    {
        ArgumentNullException.ThrowIfNull(assignment);

        if (assignment.WorkOrderId != Id)
        {
            throw new ArgumentException("Назначение относится к другому наряду.", nameof(assignment));
        }

        if (assignment.ContractorId != ContractorId)
        {
            throw new ArgumentException("Назначение относится к другой организации.", nameof(assignment));
        }

        EnsureCanReassign();

        if (!assignment.IsActive)
        {
            throw new ArgumentException("Заменяющее назначение должно быть активным.", nameof(assignment));
        }

        if (_assignments.Any(item => item.IsActive))
        {
            throw new InvalidOperationException(
                $"У наряда {Id} уже есть активное назначение исполнителей.");
        }

        if (_assignments.Count == 0)
        {
            throw new InvalidOperationException(
                $"У наряда {Id} нет предыдущего назначения для переназначения.");
        }

        _assignments.Add(assignment);
    }

    /// <summary>
    /// Отправляет отчёт о выполнении и переводит наряд на проверку.
    /// </summary>
    /// <param name="completion">Отчёт, относящийся к этому наряду.</param>
    /// <param name="now">Момент отправки отчёта.</param>
    /// <exception cref="ArgumentException">Отчёт относится к другому наряду.</exception>
    /// <exception cref="InvalidOperationException">
    /// Наряд не в состоянии InProgress или не имеет активного назначения.
    /// </exception>
    public void SubmitCompletion(WorkCompletion completion, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(completion);

        if (completion.WorkOrderId != Id)
        {
            throw new ArgumentException("Отчёт относится к другому наряду.", nameof(completion));
        }

        if (Status != WorkOrderStatus.InProgress)
        {
            throw new InvalidOperationException(
                $"Отправить отчёт в состоянии {Status} нельзя.");
        }

        if (CurrentAssignment is null)
        {
            throw new InvalidOperationException(
                $"У наряда {Id} нет активного назначения исполнителей.");
        }

        _completions.Add(completion);
        Status = WorkOrderStatus.CompletionReview;
        Touch(now);
    }

    /// <summary>
    /// Возвращает наряд в работу после отклонения отчёта.
    /// </summary>
    /// <param name="now">Момент возврата.</param>
    /// <exception cref="InvalidOperationException">
    /// Наряд не в состоянии CompletionReview.
    /// </exception>
    public void ReturnToWork(DateTimeOffset now)
    {
        if (Status != WorkOrderStatus.CompletionReview)
        {
            throw new InvalidOperationException(
                $"Вернуть в работу наряд в состоянии {Status} нельзя.");
        }

        Status = WorkOrderStatus.InProgress;
        Touch(now);
    }

    /// <summary>
    /// Закрывает наряд с указанной причиной и останавливает активный SLA.
    /// </summary>
    /// <param name="reason">Причина закрытия.</param>
    /// <param name="now">Момент закрытия.</param>
    /// <exception cref="InvalidOperationException">Наряд уже закрыт.</exception>
    public void Close(WorkOrderCloseReason reason, DateTimeOffset now)
    {
        if (Status == WorkOrderStatus.Closed)
        {
            throw new InvalidOperationException($"Наряд {Id} уже закрыт.");
        }

        ActiveSlaInterval?.Stop(
            reason switch
            {
                WorkOrderCloseReason.Resolved => SlaStopReason.Resolved,
                WorkOrderCloseReason.Reassigned => SlaStopReason.Reassigned,
                WorkOrderCloseReason.Cancelled => SlaStopReason.WorkOrderClosed,
                _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Неизвестная причина закрытия."),
            },
            now);

        Status = WorkOrderStatus.Closed;
        CloseReason = reason;
        ClosedAt = now;
        if (reason == WorkOrderCloseReason.Resolved)
        {
            ResolvedAt = now;
        }

        Touch(now);
    }

    /// <summary>
    /// Назначает наряд организации по снимку инцидента.
    /// </summary>
    /// <param name="primaryIncidentId">Первый инцидент наряда.</param>
    /// <param name="categoryCode">Код категории из NSI.</param>
    /// <param name="cityCode">Код города объекта из NSI.</param>
    /// <param name="assetId">Объект из NSI, необязателен.</param>
    /// <param name="latitude">Широта инцидента.</param>
    /// <param name="longitude">Долгота инцидента.</param>
    /// <param name="contractorId">Ответственная организация.</param>
    /// <param name="projectionVersion">Версия каталога, по которой принято решение.</param>
    /// <param name="slaPlan">Выбранный норматив SLA.</param>
    /// <param name="triggerEventId">Событие, по которому запущен интервал SLA.</param>
    /// <param name="now">Момент назначения.</param>
    /// <param name="addressText">Адрес инцидента — снимок наряда.</param>
    /// <param name="sourceComplaintId">Претензия, по которой создан наряд, если применимо.</param>
    /// <param name="routedFacilityId">Объект, по которому маршрутизатор выбрал организацию.</param>
    /// <returns>Новый наряд в статусе <see cref="WorkOrderStatus.Assigned"/>.</returns>
    /// <exception cref="ArgumentException">Нарушен инвариант наряда.</exception>
    public static WorkOrder Assign(
        Guid primaryIncidentId,
        string categoryCode,
        string cityCode,
        Guid? assetId,
        double latitude,
        double longitude,
        Guid contractorId,
        long projectionVersion,
        SlaPlan slaPlan,
        Guid triggerEventId,
        DateTimeOffset now,
        string? addressText = null,
        Guid? sourceComplaintId = null,
        Guid? routedFacilityId = null)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(primaryIncidentId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(contractorId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(cityCode);
        ArgumentOutOfRangeException.ThrowIfLessThan(latitude, -90d);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(latitude, 90d);
        ArgumentOutOfRangeException.ThrowIfLessThan(longitude, -180d);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(longitude, 180d);
        ArgumentOutOfRangeException.ThrowIfLessThan(projectionVersion, 1);
        ArgumentNullException.ThrowIfNull(slaPlan);
        if (sourceComplaintId == Guid.Empty)
        {
            throw new ArgumentException("Идентификатор претензии не может быть пустым.", nameof(sourceComplaintId));
        }

        var workOrder = new WorkOrder
        {
            Id = Guid.CreateVersion7(),
            PrimaryIncidentId = primaryIncidentId,
            CategoryCode = categoryCode,
            CityCode = cityCode,
            AssetId = assetId,
            AddressText = NormalizeAddressText(addressText),
            Latitude = latitude,
            Longitude = longitude,
            ContractorId = contractorId,
            RoutedFacilityId = routedFacilityId,
            SourceComplaintId = sourceComplaintId,
            Status = WorkOrderStatus.Assigned,
            ProjectionVersion = projectionVersion,
            AssignmentVersion = 1,
            CreatedAt = now,
            UpdatedAt = now,
            AssignedAt = now,
        };

        workOrder._slaIntervals.Add(SlaInterval.Start(
            workOrderId: workOrder.Id,
            intervalIndex: 1,
            plan: slaPlan,
            triggerEventId: triggerEventId,
            startedAt: now));

        return workOrder;
    }

    /// <summary>Создаёт наряд без организации: ответственного определить не удалось.</summary>
    /// <param name="primaryIncidentId">Инцидент, по которому нужен ручной разбор.</param>
    /// <param name="categoryCode">Код категории.</param>
    /// <param name="cityCode">Код города, если он известен при маршрутизации.</param>
    /// <param name="assetId">Объект инфраструктуры, если известен.</param>
    /// <param name="latitude">Широта.</param>
    /// <param name="longitude">Долгота.</param>
    /// <param name="projectionVersion">Версия каталога, по которой принималось решение.</param>
    /// <param name="reason">Причина передачи на ручной разбор.</param>
    /// <param name="now">Момент создания.</param>
    /// <param name="addressText">Адрес инцидента, если известен.</param>
    /// <param name="routedFacilityId">Объект, по которому маршрутизатор выбрал организацию.</param>
    /// <returns>Наряд в статусе <see cref="WorkOrderStatus.ManualReview"/> без организации.</returns>
    public static WorkOrder CreateForManualReview(
        Guid primaryIncidentId,
        string categoryCode,
        string? cityCode,
        Guid? assetId,
        double latitude,
        double longitude,
        long projectionVersion,
        string reason,
        DateTimeOffset now,
        string? addressText = null,
        Guid? routedFacilityId = null)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(primaryIncidentId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryCode);
        ArgumentOutOfRangeException.ThrowIfLessThan(projectionVersion, 1);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        return new WorkOrder
        {
            Id = Guid.CreateVersion7(),
            PrimaryIncidentId = primaryIncidentId,
            CategoryCode = categoryCode,
            CityCode = cityCode,
            AssetId = assetId,
            AddressText = NormalizeAddressText(addressText),
            Latitude = latitude,
            Longitude = longitude,
            ContractorId = Guid.Empty,
            RoutedFacilityId = routedFacilityId,
            Status = WorkOrderStatus.ManualReview,
            ProjectionVersion = projectionVersion,
            AssignmentVersion = 0,
            CreatedAt = now,
            UpdatedAt = now,
            AssignedAt = now,
            ManualReviewReason = reason,
        };
    }

    private void Touch(DateTimeOffset now)
    {
        UpdatedAt = now;
        Version++;
    }

    private static string? NormalizeAddressText(string? addressText)
    {
        if (string.IsNullOrWhiteSpace(addressText))
        {
            return null;
        }

        var normalized = addressText.Trim();
        return normalized.Length > 500
            ? normalized[..500]
            : normalized;
    }

    private void EnsureCanReassign()
    {
        if (Status is not (WorkOrderStatus.Accepted or WorkOrderStatus.InProgress))
        {
            throw new InvalidOperationException(
                $"Переназначить исполнителей в состоянии {Status} нельзя.");
        }
    }
}
