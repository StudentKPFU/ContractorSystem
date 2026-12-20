using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AuditService.Infrastructure.Kafka;
using Xunit;

namespace Integration.Tests.Audit;

public sealed class AuditEnvelopeParserTests
{
    private static readonly Guid EventId = Guid.Parse("e8e1c0c1-03d4-4c62-9ca4-cac3d8f51111");
    private static readonly Guid CorrelationId = Guid.Parse("e8e1c0c1-03d4-4c62-9ca4-cac3d8f52222");

    [Theory]
    [InlineData("IncidentCreated", "Incident")]
    [InlineData("ResidentDecisionReceived", "Incident")]
    [InlineData("IncidentClosed", "Incident")]
    [InlineData("WorkOrderAssigned", "WorkOrder")]
    [InlineData("ManualReviewOpened", "WorkOrder")]
    [InlineData("ManualReviewDecisionRecorded", "WorkOrder")]
    [InlineData("AttachmentUploaded", "Attachment")]
    [InlineData("CatalogVersionPublished", "CatalogScope")]
    public void TryParse_preserves_envelope_and_resolves_aggregate(string eventType, string expectedAggregate)
    {
        var raw = CreateEnvelope(eventType);

        var parsed = AuditEnvelopeParser.TryParse(
            raw,
            "incident.events",
            partition: 2,
            offset: 15,
            kafkaKey: "aggregate-42",
            out var row,
            out var error);

        Assert.True(parsed, error);
        Assert.NotNull(row);
        Assert.Equal(EventId, row.EventId);
        Assert.Equal(eventType, row.EventType);
        Assert.Equal(expectedAggregate, row.AggregateType);
        Assert.Equal("aggregate-42", row.AggregateId);
        Assert.Equal((uint)2, row.KafkaPartition);
        Assert.Equal((ulong)15, row.KafkaOffset);
        Assert.Equal(CorrelationId, row.CorrelationId);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant(), row.RawSha256);
        Assert.Equal(Encoding.UTF8.GetString(raw), row.RawEnvelope);
    }

    [Theory]
    [InlineData("FutureEvent", 1)]
    [InlineData("ReportCreated", 1)]
    [InlineData("WorkOrderAssigned", 2)]
    public void TryParse_unknown_contract_sets_unknown_aggregate(string eventType, int eventVersion)
    {
        var raw = CreateEnvelope(eventType, eventVersion);

        var parsed = AuditEnvelopeParser.TryParse(
            raw,
            "incident.events",
            partition: 2,
            offset: 15,
            kafkaKey: "aggregate-42",
            out var row,
            out var error);

        Assert.True(parsed, error);
        Assert.Equal("Unknown", row!.AggregateType);
    }

    [Fact]
    public void TryParse_prefers_aggregate_type_from_kafka_header()
    {
        var parsed = AuditEnvelopeParser.TryParse(CreateEnvelope("FutureEvent"), "incident.events", 0, 1,
            "aggregate-42", out var row, out _, "NewAggregate");

        Assert.True(parsed);
        Assert.Equal("NewAggregate", row!.AggregateType);
    }

    [Fact]
    public void TryParse_rejects_malformed_json()
    {
        var parsed = AuditEnvelopeParser.TryParse(
            Encoding.UTF8.GetBytes("not-json"),
            "incident.events",
            partition: 0,
            offset: 1,
            kafkaKey: "aggregate-42",
            out var row,
            out var error);

        Assert.False(parsed);
        Assert.Null(row);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void TryParse_rejects_incomplete_envelope()
    {
        var parsed = AuditEnvelopeParser.TryParse(
            JsonSerializer.SerializeToUtf8Bytes(new { eventId = EventId }),
            "incident.events",
            partition: 0,
            offset: 1,
            kafkaKey: "aggregate-42",
            out var row,
            out var error);

        Assert.False(parsed);
        Assert.Null(row);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Theory]
    [InlineData("\"1\"")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("0")]
    public void TryParse_rejects_invalid_event_version(string version)
    {
        var json = Encoding.UTF8.GetString(CreateEnvelope("ReportCreated"))
            .Replace("\"eventVersion\":1", $"\"eventVersion\":{version}", StringComparison.Ordinal);

        var parsed = AuditEnvelopeParser.TryParse(
            Encoding.UTF8.GetBytes(json), "incident.events", 0, 1, "aggregate-42", out var row, out _);

        Assert.False(parsed);
        Assert.Null(row);
    }

    [Theory]
    [InlineData("0001-01-01T00:00:00Z")]
    [InlineData("2300-01-01T00:00:00Z")]
    public void TryParse_rejects_timestamps_outside_clickhouse_range(string timestamp)
    {
        var json = Encoding.UTF8.GetString(CreateEnvelope("ReportCreated"))
            .Replace("2026-12-18T12:15:00+00:00", timestamp, StringComparison.Ordinal);
        var parsed = AuditEnvelopeParser.TryParse(
            Encoding.UTF8.GetBytes(json), "incident.events", 0, 1, "aggregate-42", out _, out _);
        Assert.False(parsed);
    }

    [Fact]
    public void TryParse_rejects_event_without_kafka_key()
    {
        var parsed = AuditEnvelopeParser.TryParse(
            CreateEnvelope("ReportCreated"),
            "incident.events",
            partition: 0,
            offset: 1,
            kafkaKey: null,
            out var row,
            out var error);

        Assert.False(parsed);
        Assert.Null(row);
        Assert.Contains("key", error, StringComparison.OrdinalIgnoreCase);
    }

    private static byte[] CreateEnvelope(string eventType, int eventVersion = 1)
        => JsonSerializer.SerializeToUtf8Bytes(new
        {
            eventId = EventId,
            eventType,
            eventVersion,
            occurredAt = new DateTimeOffset(2026, 12, 18, 12, 15, 0, TimeSpan.Zero),
            correlationId = CorrelationId,
            payload = new { value = 1 },
        });
}
