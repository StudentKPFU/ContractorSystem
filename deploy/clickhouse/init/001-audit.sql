CREATE DATABASE IF NOT EXISTS audit;

-- Append-only event rows. ClickHouse does not enforce uniqueness of event_id;
-- reads deduplicate by event_id and compare raw_sha256 to detect conflicts.
CREATE TABLE IF NOT EXISTS audit.event_store
(
    event_id UUID,
    topic LowCardinality(String),
    kafka_partition UInt32,
    kafka_offset UInt64,
    aggregate_type LowCardinality(String),
    aggregate_id String,
    event_type LowCardinality(String),
    event_version UInt32,
    occurred_at DateTime64(3, 'UTC'),
    ingested_at DateTime64(3, 'UTC') DEFAULT now64(3, 'UTC'),
    correlation_id UUID,
    causation_id Nullable(UUID),
    actor_id Nullable(UUID),
    actor_role Nullable(String),
    tenant_id Nullable(UUID),
    raw_envelope String,
    raw_sha256 FixedString(64),
    INDEX event_id_bloom event_id TYPE bloom_filter(0.01) GRANULARITY 4
)
ENGINE = MergeTree
PARTITION BY toYYYYMM(ingested_at)
ORDER BY
(
    aggregate_type,
    aggregate_id,
    occurred_at,
    event_id,
    topic,
    kafka_partition,
    kafka_offset
)
SETTINGS index_granularity = 8192;

-- Invalid envelopes are durably quarantined before their Kafka offsets are committed.
CREATE TABLE IF NOT EXISTS audit.event_ingest_failure
(
    topic LowCardinality(String),
    kafka_partition UInt32,
    kafka_offset UInt64,
    raw_value_base64 String,
    error_message String,
    ingested_at DateTime64(3, 'UTC') DEFAULT now64(3, 'UTC')
)
ENGINE = MergeTree
PARTITION BY toYYYYMM(ingested_at)
ORDER BY (topic, kafka_partition, kafka_offset, ingested_at)
SETTINGS index_granularity = 8192;
