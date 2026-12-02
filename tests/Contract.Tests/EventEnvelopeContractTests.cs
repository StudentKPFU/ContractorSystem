using System.Text.Json;
using System.Text.Json.Nodes;
using Contracts.Events;
using Contracts.Events.Incident;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Конверт события против <c>contracts/event-envelope.schema.json</c>.
/// </summary>
public class EventEnvelopeContractTests
{
    private static readonly JsonSchema EnvelopeSchema = TestContracts.Load("event-envelope.schema.json");

    [Fact]
    public void SerializedEnvelope_MatchesEnvelopeSchema()
    {
        var json = EventSerializer.Serialize(SampleEnvelope());

        TestContracts.AssertValid(EnvelopeSchema, json);
    }

    [Fact]
    public void SerializedEnvelope_ContainsCatalogEventTypeAndVersion()
    {
        var envelope = SampleEnvelope();

        using var document = JsonDocument.Parse(EventSerializer.Serialize(envelope));
        var root = document.RootElement;

        Assert.Equal("IncidentCreated", root.GetProperty("eventType").GetString());
        Assert.Equal(1, root.GetProperty("eventVersion").GetInt32());
    }

    [Fact]
    public void SerializedEnvelope_OmitsEmptyOptionalFields()
    {
        var json = JsonNodes(EventSerializer.Serialize(SampleEnvelope()));

        // Необязательные поля конверта не пишутся: схема их не требует, а null допустим не везде.
        Assert.False(json.ContainsKey("causationId"));
        Assert.False(json.ContainsKey("actorId"));
        Assert.False(json.ContainsKey("actorRole"));
        Assert.False(json.ContainsKey("tenantId"));
    }

    [Fact]
    public void RoundTrip_PreservesEnvelopeFields()
    {
        var original = SampleEnvelope() with { TenantId = Guid.CreateVersion7(), ActorRole = "Dispatcher" };

        var restored = EventSerializer.Deserialize<EventEnvelope<IncidentCreatedV1>>(
            EventSerializer.Serialize(original));

        Assert.Equal(original.EventId, restored.EventId);
        Assert.Equal(original.EventType, restored.EventType);
        Assert.Equal(original.EventVersion, restored.EventVersion);
        Assert.Equal(original.OccurredAt, restored.OccurredAt);
        Assert.Equal(original.CorrelationId, restored.CorrelationId);
        Assert.Equal(original.TenantId, restored.TenantId);
        Assert.Equal(original.ActorRole, restored.ActorRole);
        Assert.Equal(original.Payload.IncidentId, restored.Payload.IncidentId);
        Assert.Equal(original.Payload.CategoryCode, restored.Payload.CategoryCode);
    }

    [Fact]
    public void Deserialization_FailsWhenRequiredFieldIsMissing()
    {
        var json = JsonNodes(EventSerializer.Serialize(SampleEnvelope()));
        json.Remove("eventId");

        var exception = Assert.Throws<JsonException>(
            () => EventSerializer.Deserialize<EventEnvelope<IncidentCreatedV1>>(json.ToJsonString()));

        Assert.Contains("eventId", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Deserialization_FailsOnUnknownField()
    {
        var json = JsonNodes(EventSerializer.Serialize(SampleEnvelope()));
        json["unexpected"] = "значение";

        // Схема объявляет additionalProperties: false — лишнее поле должно отбрасываться с ошибкой.
        Assert.Throws<JsonException>(
            () => EventSerializer.Deserialize<EventEnvelope<IncidentCreatedV1>>(json.ToJsonString()));
    }

    [Fact]
    public void Create_FillsEventTypeAndVersionFromPayloadContract()
    {
        var envelope = EventEnvelope<IncidentCreatedV1>.Create(
            SamplePayload(),
            correlationId: Guid.CreateVersion7());

        Assert.Equal(IncidentCreatedV1.EventType, envelope.EventType);
        Assert.Equal(IncidentCreatedV1.EventVersion, envelope.EventVersion);
        Assert.NotEqual(Guid.Empty, envelope.EventId);
        Assert.NotEqual(default, envelope.OccurredAt);
    }

    private static EventEnvelope<IncidentCreatedV1> SampleEnvelope()
        => EventEnvelope<IncidentCreatedV1>.Create(
            SamplePayload(),
            correlationId: CorrelationId,
            occurredAt: OccurredAt);

    private static IncidentCreatedV1 SamplePayload()
        => new()
        {
            IncidentId = IncidentId,
            ReportId = ReportId,
            ResidentId = ResidentId,
            CategoryCode = "WATER",
            Latitude = 55.752,
            Longitude = 49.124,
            AttachmentIds = [AttachmentId],
            RegisteredAt = RegisteredAt,
        };

    /// <summary>Разбирает JSON в объект, чтобы менять его в тестах.</summary>
    private static JsonObject JsonNodes(string json)
        => JsonNode.Parse(json)!.AsObject();

    private static readonly Guid IncidentId = Guid.Parse("018f0000-0000-7000-8000-000000000001");
    private static readonly Guid ReportId = Guid.Parse("018f0000-0000-7000-8000-000000000002");
    private static readonly Guid ResidentId = Guid.Parse("018f0000-0000-7000-8000-000000000003");
    private static readonly Guid AttachmentId = Guid.Parse("018f0000-0000-7000-8000-000000000004");
    private static readonly Guid CorrelationId = Guid.Parse("018f0000-0000-7000-8000-000000000005");
    private static readonly DateTimeOffset OccurredAt = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset RegisteredAt = new(2026, 12, 2, 9, 59, 0, TimeSpan.Zero);
}
