using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Contracts.Messaging.Inbox;

/// <summary>
/// Конфигурация таблицы <c>inbox</c>. Подключается к <see cref="DbContext"/> каждого сервиса.
/// </summary>
/// <remarks>
/// Имена колонок заданы явно в <c>snake_case</c> — так же, как в <c>outbox</c> и в схемах
/// <c>docs/diagrams/database</c>.
/// </remarks>
public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    /// <summary>Имя таблицы. Одинаково во всех сервисах.</summary>
    public const string TableName = "inbox";

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable(TableName);

        // Составной ключ: одно и то же событие может обработать каждая consumer group.
        builder.HasKey(message => new { message.ConsumerName, message.EventId });

        builder.Property(message => message.ConsumerName).HasColumnName("consumer_name").HasMaxLength(128).IsRequired();
        builder.Property(message => message.EventId).HasColumnName("event_id");
        builder.Property(message => message.EventType).HasColumnName("event_type").HasMaxLength(128).IsRequired();
        builder.Property(message => message.ProcessedAt).HasColumnName("processed_at").IsRequired();

        // Задел под очистку старых записей: сама очистка появится после MVP.
        builder.HasIndex(message => message.ProcessedAt).HasDatabaseName("ix_inbox_processed_at");
    }
}
