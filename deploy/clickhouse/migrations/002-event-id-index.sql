-- Run against an existing Audit database created before the event_id index was added.
ALTER TABLE audit.event_store
    ADD INDEX IF NOT EXISTS event_id_bloom event_id TYPE bloom_filter(0.01) GRANULARITY 4;
ALTER TABLE audit.event_store MATERIALIZE INDEX event_id_bloom;
