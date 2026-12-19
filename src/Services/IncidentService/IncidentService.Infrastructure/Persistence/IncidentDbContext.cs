using Contracts.Messaging;
using Contracts.Messaging.Inbox;
using Contracts.Messaging.Outbox;
using IncidentService.Domain.Incidents;
using IncidentService.Domain.Reports;
using IncidentService.Infrastructure.Catalog;
using IncidentService.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace IncidentService.Infrastructure.Persistence;

/// <summary>
/// Контекст базы Incident Service: обращения, инциденты и общие таблицы обмена.
/// </summary>
/// <remarks>
/// <c>outbox</c> и <c>inbox</c> подключаются из <see cref="Contracts.Messaging"/> с общей
/// структурой для всех сервисов (ADR-019). На этом шаге <c>inbox</c> ещё не используется:
/// он понадобится, когда Incident начнёт читать события Dispatch.
/// </remarks>
/// <param name="options">Параметры контекста.</param>
public sealed class IncidentDbContext(DbContextOptions<IncidentDbContext> options) : DbContext(options)
{
    /// <summary>Обращения жителей.</summary>
    public DbSet<Report> Reports => Set<Report>();

    /// <summary>Вложения обращений.</summary>
    public DbSet<ReportAttachment> ReportAttachments => Set<ReportAttachment>();

    /// <summary>Инциденты.</summary>
    public DbSet<Incident> Incidents => Set<Incident>();

    /// <summary>Окна подтверждения жителем.</summary>
    public DbSet<IncidentComplaintWindow> ComplaintWindows => Set<IncidentComplaintWindow>();

    /// <summary>Решения жителей по результатам работ.</summary>
    public DbSet<ResidentDecision> ResidentDecisions => Set<ResidentDecision>();

    /// <summary>Локальная проекция категорий NSI.</summary>
    public DbSet<CategoryProjection> CategoryProjections => Set<CategoryProjection>();

    /// <summary>Состояние синхронизации справочника категорий.</summary>
    public DbSet<CategoryProjectionState> CategoryProjectionStates => Set<CategoryProjectionState>();

    /// <summary>События, ожидающие публикации в Kafka.</summary>
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    /// <summary>Обработанные входящие события.</summary>
    public DbSet<InboxMessage> Inbox => Set<InboxMessage>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfiguration(new ReportConfiguration());
        modelBuilder.ApplyConfiguration(new ReportAttachmentConfiguration());
        modelBuilder.ApplyConfiguration(new IncidentConfiguration());
        modelBuilder.ApplyConfiguration(new IncidentComplaintWindowConfiguration());
        modelBuilder.ApplyConfiguration(new ResidentDecisionConfiguration());
        modelBuilder.ApplyConfiguration(new CategoryProjectionConfiguration());
        modelBuilder.ApplyConfiguration(new CategoryProjectionStateConfiguration());

        modelBuilder.ApplyOutboxConfiguration();
        modelBuilder.ApplyInboxConfiguration();

        base.OnModelCreating(modelBuilder);
    }
}
