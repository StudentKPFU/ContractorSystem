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
    private WorkOrder()
    {
        // Для EF Core: материализация сущности из БД.
    }

    /// <summary>Идентификатор наряда.</summary>
    public Guid Id { get; private set; }

    /// <summary>Первый инцидент группы. Без внешнего ключа: инцидент живёт в другой базе.</summary>
    public Guid PrimaryIncidentId { get; private set; }

    /// <summary>Код категории из справочника NSI — снимок на момент назначения.</summary>
    public string CategoryCode { get; private set; } = string.Empty;

    /// <summary>Объект инфраструктуры из NSI — снимок, необязателен.</summary>
    public Guid? AssetId { get; private set; }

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

    /// <summary>Момент создания.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Момент последнего изменения.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Момент назначения организации.</summary>
    public DateTimeOffset AssignedAt { get; private set; }

    /// <summary>
    /// Назначает наряд организации по снимку инцидента.
    /// </summary>
    /// <param name="primaryIncidentId">Первый инцидент наряда.</param>
    /// <param name="categoryCode">Код категории из NSI.</param>
    /// <param name="assetId">Объект из NSI, необязателен.</param>
    /// <param name="latitude">Широта инцидента.</param>
    /// <param name="longitude">Долгота инцидента.</param>
    /// <param name="contractorId">Ответственная организация.</param>
    /// <param name="projectionVersion">Версия каталога, по которой принято решение.</param>
    /// <param name="now">Момент назначения.</param>
    /// <returns>Новый наряд в статусе <see cref="WorkOrderStatus.Assigned"/>.</returns>
    /// <exception cref="ArgumentException">Нарушен инвариант наряда.</exception>
    public static WorkOrder Assign(
        Guid primaryIncidentId,
        string categoryCode,
        Guid? assetId,
        double latitude,
        double longitude,
        Guid contractorId,
        long projectionVersion,
        DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(primaryIncidentId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(contractorId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryCode);
        ArgumentOutOfRangeException.ThrowIfLessThan(latitude, -90d);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(latitude, 90d);
        ArgumentOutOfRangeException.ThrowIfLessThan(longitude, -180d);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(longitude, 180d);
        ArgumentOutOfRangeException.ThrowIfLessThan(projectionVersion, 1);

        return new WorkOrder
        {
            Id = Guid.CreateVersion7(),
            PrimaryIncidentId = primaryIncidentId,
            CategoryCode = categoryCode,
            AssetId = assetId,
            Latitude = latitude,
            Longitude = longitude,
            ContractorId = contractorId,
            Status = WorkOrderStatus.Assigned,
            ProjectionVersion = projectionVersion,
            AssignmentVersion = 1,
            CreatedAt = now,
            UpdatedAt = now,
            AssignedAt = now,
        };
    }

    /// <summary>Создаёт наряд без организации: ответственного определить не удалось.</summary>
    /// <param name="primaryIncidentId">Инцидент, по которому нужен ручной разбор.</param>
    /// <param name="categoryCode">Код категории.</param>
    /// <param name="assetId">Объект инфраструктуры, если известен.</param>
    /// <param name="latitude">Широта.</param>
    /// <param name="longitude">Долгота.</param>
    /// <param name="projectionVersion">Версия каталога, по которой принималось решение.</param>
    /// <param name="now">Момент создания.</param>
    /// <returns>Наряд в статусе <see cref="WorkOrderStatus.ManualReview"/> без организации.</returns>
    public static WorkOrder CreateForManualReview(
        Guid primaryIncidentId,
        string categoryCode,
        Guid? assetId,
        double latitude,
        double longitude,
        long projectionVersion,
        DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(primaryIncidentId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryCode);
        ArgumentOutOfRangeException.ThrowIfLessThan(projectionVersion, 1);

        return new WorkOrder
        {
            Id = Guid.CreateVersion7(),
            PrimaryIncidentId = primaryIncidentId,
            CategoryCode = categoryCode,
            AssetId = assetId,
            Latitude = latitude,
            Longitude = longitude,
            ContractorId = Guid.Empty,
            Status = WorkOrderStatus.ManualReview,
            ProjectionVersion = projectionVersion,
            AssignmentVersion = 0,
            CreatedAt = now,
            UpdatedAt = now,
            AssignedAt = now,
        };
    }
}
