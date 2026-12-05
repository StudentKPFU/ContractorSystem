using Contracts.Messaging;
using Contracts.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Infrastructure.Persistence;

/// <summary>
/// Контекст базы Dispatch Service: наряды, SLA и проекции справочников.
/// </summary>
/// <remarks>
/// Кроме собственных сущностей содержит общие таблицы обмена — <c>outbox</c>
/// и, позже, <c>inbox</c>. Таблица Outbox подключается из <see cref="Contracts.Messaging"/>,
/// чтобы структура была одинаковой во всех сервисах (ADR-019).
/// </remarks>
/// <param name="options">Параметры контекста.</param>
public sealed class DispatchDbContext(DbContextOptions<DispatchDbContext> options) : DbContext(options)
{
    /// <summary>События, ожидающие публикации в Kafka.</summary>
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyOutboxConfiguration();

        base.OnModelCreating(modelBuilder);
    }
}
