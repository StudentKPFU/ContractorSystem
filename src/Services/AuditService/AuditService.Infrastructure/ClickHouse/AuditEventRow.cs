using System.Text.Json.Serialization;

namespace AuditService.Infrastructure.ClickHouse;

/// <summary>Строка для вставки в audit.event_store.</summary>
public sealed record AuditEventRow(
    [property: JsonPropertyName("event_id")] Guid EventId,
    [property: JsonPropertyName("topic")] string Topic,
    [property: JsonPropertyName("kafka_partition")] uint KafkaPartition,
    [property: JsonPropertyName("kafka_offset")] ulong KafkaOffset,
    [property: JsonPropertyName("aggregate_type")] string AggregateType,
    [property: JsonPropertyName("aggregate_id")] string AggregateId,
    [property: JsonPropertyName("event_type")] string EventType,
    [property: JsonPropertyName("event_version")] uint EventVersion,
    [property: JsonPropertyName("occurred_at")] DateTimeOffset OccurredAt,
    [property: JsonPropertyName("correlation_id")] Guid CorrelationId,
    [property: JsonPropertyName("causation_id")] Guid? CausationId,
    [property: JsonPropertyName("actor_id")] Guid? ActorId,
    [property: JsonPropertyName("actor_role")] string? ActorRole,
    [property: JsonPropertyName("tenant_id")] Guid? TenantId,
    [property: JsonPropertyName("raw_envelope")] string RawEnvelope,
    [property: JsonPropertyName("raw_sha256")] string RawSha256);

/// <summary>Строка для вставки в audit.event_ingest_failure.</summary>
public sealed record AuditIngestFailureRow(
    [property: JsonPropertyName("topic")] string Topic,
    [property: JsonPropertyName("kafka_partition")] uint KafkaPartition,
    [property: JsonPropertyName("kafka_offset")] ulong KafkaOffset,
    [property: JsonPropertyName("raw_value_base64")] string RawValueBase64,
    [property: JsonPropertyName("error_message")] string ErrorMessage);
