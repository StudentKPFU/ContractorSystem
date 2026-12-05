namespace Contracts.Messaging.Outbox;

/// <summary>
/// Событие, ожидающее публикации в Kafka.
/// </summary>
/// <remarks>
/// Запись создаётся в той же транзакции, что и бизнес-изменение (ADR-002), и публикуется
/// фоновым процессом <see cref="OutboxPublisher"/>. Структура таблицы едина для всех сервисов —
/// см. <c>docs/architecture/decisions/019-unified-outbox-aggregate-contract.md</c>.
/// </remarks>
public sealed class OutboxMessage
{
    /// <summary>Порядковый номер записи. Определяет порядок публикации внутри агрегата.</summary>
    public long Id { get; init; }

    /// <summary>
    /// Идентификатор события: ключ идемпотентности для Inbox потребителя.
    /// Берётся из конверта без изменений, поэтому повторная публикация не меняет значение.
    /// </summary>
    public Guid EventId { get; init; }

    /// <summary>Тип агрегата: <c>Incident</c>, <c>WorkOrder</c>, <c>Penalty</c> и другие из <see cref="AggregateTypes"/>.</summary>
    public string AggregateType { get; init; } = string.Empty;

    /// <summary>
    /// Идентификатор агрегата. Он же ключ партиционирования Kafka.
    /// </summary>
    /// <remarks>
    /// Строка, а не <see cref="Guid"/>: не у всех событий агрегат имеет uuid. События NSI
    /// ключуются по имени справочника (<c>scope</c>: <c>Cities</c>, <c>Facilities</c> и т. д.),
    /// а каталог событий задаёт ключ на каждое событие, а не на топик. Хранение ключа строкой
    /// позволяет всем сервисам передавать его в Kafka без преобразований и сохраняет порядок
    /// событий одного агрегата в одной партиции.
    /// </remarks>
    public string AggregateId { get; init; } = string.Empty;

    /// <summary>Имя события из каталога.</summary>
    public string EventType { get; init; } = string.Empty;

    /// <summary>Версия контракта события.</summary>
    public int EventVersion { get; init; }

    /// <summary>
    /// Сериализованный конверт события целиком — включая обязательные поля конверта.
    /// Хранится в таком виде, чтобы публикатор отправлял в Kafka готовое сообщение без
    /// реконструкции. Колонки <see cref="EventId"/>, <see cref="EventType"/> и
    /// <see cref="EventVersion"/> дублируют значения из JSON для выборки и фильтрации в SQL.
    /// </summary>
    public string Payload { get; init; } = string.Empty;

    /// <summary>Число неудачных попыток публикации.</summary>
    public int Attempts { get; init; }

    /// <summary>Момент, раньше которого повторять публикацию не нужно. <c>null</c> — можно сейчас.</summary>
    public DateTimeOffset? NextAttemptAt { get; init; }

    /// <summary>Момент записи события в Outbox.</summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Момент успешной публикации. <c>null</c> — событие ещё не опубликовано.</summary>
    public DateTimeOffset? PublishedAt { get; init; }
}
