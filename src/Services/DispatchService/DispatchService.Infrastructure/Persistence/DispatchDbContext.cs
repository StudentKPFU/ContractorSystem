using Contracts.Messaging;
using Contracts.Messaging.Inbox;
using Contracts.Messaging.Outbox;
using DispatchService.Application.Persistence;
using DispatchService.Domain.Complaints;
using DispatchService.Domain.Reviews;
using DispatchService.Domain.WorkOrders;
using DispatchService.Infrastructure.Sla;
using DispatchService.Infrastructure.Persistence.Configurations;
using DispatchService.Infrastructure.Projections;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DispatchService.Infrastructure.Persistence;

/// <summary>
/// Контекст базы Dispatch Service: наряды, SLA и проекции справочников.
/// </summary>
/// <remarks>
/// Кроме собственных сущностей содержит общие таблицы обмена — <c>outbox</c> и <c>inbox</c>.
/// Они подключаются из <see cref="Contracts.Messaging"/>, чтобы структура была одинаковой
/// во всех сервисах (ADR-019).
/// </remarks>
/// <param name="options">Параметры контекста.</param>
public sealed class DispatchDbContext(DbContextOptions<DispatchDbContext> options)
    : DbContext(options), IDispatchDbContext
{
    /// <summary>Наряды на устранение инцидентов.</summary>
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();

    /// <summary>Связи нарядов с инцидентами и снимки полей инцидента.</summary>
    public DbSet<WorkOrderIncident> WorkOrderIncidents => Set<WorkOrderIncident>();

    /// <summary>Претензии жителей к результатам работ.</summary>
    public DbSet<ResidentComplaint> ResidentComplaints => Set<ResidentComplaint>();

    /// <summary>Ручные разборы нарядов мэрией.</summary>
    public DbSet<ManualReview> ManualReviews => Set<ManualReview>();

    /// <summary>Интервалы SLA нарядов.</summary>
    public DbSet<SlaInterval> SlaIntervals => Set<SlaInterval>();

    /// <summary>Зафиксированные нарушения SLA.</summary>
    public DbSet<SlaViolation> SlaViolations => Set<SlaViolation>();

    /// <summary>Позиции фоновых сканеров SLA.</summary>
    public DbSet<SlaScanCursor> SlaScanCursors => Set<SlaScanCursor>();

    /// <summary>Назначения исполнителей.</summary>
    public DbSet<WorkOrderAssignment> WorkOrderAssignments => Set<WorkOrderAssignment>();

    /// <summary>Участники назначений.</summary>
    public DbSet<WorkOrderWorker> WorkOrderWorkers => Set<WorkOrderWorker>();

    /// <summary>Отчёты о выполнении работ.</summary>
    public DbSet<WorkCompletion> WorkCompletions => Set<WorkCompletion>();

    /// <summary>Вложения отчётов о выполнении.</summary>
    public DbSet<WorkCompletionAttachment> WorkCompletionAttachments => Set<WorkCompletionAttachment>();

    /// <summary>События, ожидающие публикации в Kafka.</summary>
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    /// <summary>Обработанные входящие события: защита от повторного эффекта.</summary>
    public DbSet<InboxMessage> Inbox => Set<InboxMessage>();


    /// <summary>Состояние синхронизации справочников NSI.</summary>
    public DbSet<ProjectionState> ProjectionStates => Set<ProjectionState>();

    /// <summary>Проекция городов.</summary>
    public DbSet<CityProjection> CityProjections => Set<CityProjection>();

    /// <summary>Проекция организаций.</summary>
    public DbSet<OrganizationProjection> OrganizationProjections => Set<OrganizationProjection>();

    /// <summary>Проекция категорий инцидентов.</summary>
    public DbSet<CategoryProjection> CategoryProjections => Set<CategoryProjection>();

    /// <summary>Проекция видов объектов.</summary>
    public DbSet<AssetKindProjection> AssetKindProjections => Set<AssetKindProjection>();

    /// <summary>Проекция улиц.</summary>
    public DbSet<StreetProjection> StreetProjections => Set<StreetProjection>();

    /// <summary>Проекция типов организаций.</summary>
    public DbSet<OrganizationTypeProjection> OrganizationTypeProjections => Set<OrganizationTypeProjection>();

    /// <summary>Проекция объектов инфраструктуры.</summary>
    public DbSet<FacilityProjection> FacilityProjections => Set<FacilityProjection>();

    /// <summary>Проекция адресов объектов.</summary>
    public DbSet<FacilityAddressProjection> FacilityAddressProjections => Set<FacilityAddressProjection>();

    /// <summary>Проекция ответственности за объекты.</summary>
    public DbSet<FacilityResponsibilityProjection> FacilityResponsibilityProjections => Set<FacilityResponsibilityProjection>();

    /// <summary>Проекция зон обслуживания организаций.</summary>
    public DbSet<CoverageAreaProjection> CoverageAreaProjections => Set<CoverageAreaProjection>();

    /// <summary>Проекция категорий зон обслуживания.</summary>
    public DbSet<CoverageAreaCategoryProjection> CoverageAreaCategoryProjections => Set<CoverageAreaCategoryProjection>();

    /// <summary>Проекция нормативов SLA.</summary>
    public DbSet<SlaRuleProjection> SlaRuleProjections => Set<SlaRuleProjection>();

    /// <summary>Проекция сотрудников.</summary>
    public DbSet<WorkerProjection> WorkerProjections => Set<WorkerProjection>();

    /// <summary>Проекция бригад.</summary>
    public DbSet<TeamProjection> TeamProjections => Set<TeamProjection>();

    /// <summary>Проекция состава бригад.</summary>
    public DbSet<TeamMemberProjection> TeamMemberProjections => Set<TeamMemberProjection>();

    /// <inheritdoc />
    public void ClearChangeTracker() => ChangeTracker.Clear();

    /// <inheritdoc />
    public Task<IDbContextTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken = default)
        => Database.BeginTransactionAsync(cancellationToken);

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfiguration(new WorkOrderConfiguration());
        modelBuilder.ApplyConfiguration(new WorkOrderIncidentConfiguration());
        modelBuilder.ApplyConfiguration(new ResidentComplaintConfiguration());
        modelBuilder.ApplyConfiguration(new ManualReviewConfiguration());
        modelBuilder.ApplyConfiguration(new SlaIntervalConfiguration());
        modelBuilder.ApplyConfiguration(new SlaViolationConfiguration());
        modelBuilder.ApplyConfiguration(new SlaScanCursorConfiguration());
        modelBuilder.ApplyConfiguration(new WorkOrderAssignmentConfiguration());
        modelBuilder.ApplyConfiguration(new WorkOrderWorkerConfiguration());
        modelBuilder.ApplyConfiguration(new WorkCompletionConfiguration());
        modelBuilder.ApplyConfiguration(new WorkCompletionAttachmentConfiguration());

        modelBuilder.ApplyOutboxConfiguration();
        modelBuilder.ApplyInboxConfiguration();
        modelBuilder.ApplyNsiProjections();

        base.OnModelCreating(modelBuilder);
    }
}
