using System.Text.Json;
using System.Text.Json.Nodes;
using Contracts.Events;
using Contracts.Events.Incident;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>IncidentCreated</c> v1 против <c>contracts/incident/incident-created.schema.json</c>.
/// </summary>
public class IncidentCreatedContractTests
{
    private static readonly JsonSchema IncidentCreatedSchema = TestContracts.Load("incident/incident-created.schema.json");

    private static readonly IncidentCreatedV1 FullPayload = new()
    {
        IncidentId = Guid.CreateVersion7(),
        ReportId = Guid.CreateVersion7(),
        ResidentId = Guid.CreateVersion7(),
        CategoryCode = "WATER",
        AssetId = Guid.CreateVersion7(),
        Latitude = 55.752,
        Longitude = 49.124,
        AttachmentIds = [Guid.CreateVersion7(), Guid.CreateVersion7()],
        RegisteredAt = new DateTimeOffset(2026, 12, 2, 9, 59, 0, TimeSpan.Zero),
    };

    [Fact]
    public void SerializedEvent_MatchesIncidentCreatedSchema()
    {
        var json = EventSerializer.Serialize(CreateEnvelope(FullPayload));

        TestContracts.AssertValid(IncidentCreatedSchema, json);
    }

    [Fact]
    public void SerializedEvent_MatchesSchemaWithoutOptionalFields()
    {
        // Житель и объект необязательны: обращение может прийти без привязки к объекту NSI.
        var payload = FullPayload with { ResidentId = null, AssetId = null };

        var json = EventSerializer.Serialize(CreateEnvelope(payload));

        TestContracts.AssertValid(IncidentCreatedSchema, json);
    }

    [Fact]
    public void SerializedEvent_MatchesSchemaWithEmptyAttachmentList()
    {
        // BR-INC-01: фотографии необязательны, пустой список вложений допустим.
        var json = EventSerializer.Serialize(CreateEnvelope(FullPayload with { AttachmentIds = [] }));

        TestContracts.AssertValid(IncidentCreatedSchema, json);
    }

    [Fact]
    public void SerializedEvent_MatchesSchemaWithExtremeCoordinates()
    {
        var payload = FullPayload with { Latitude = -90, Longitude = 180 };

        var json = EventSerializer.Serialize(CreateEnvelope(payload));

        TestContracts.AssertValid(IncidentCreatedSchema, json);
    }

    [Theory]
    [InlineData(90.1, 49.0)]
    [InlineData(-90.1, 49.0)]
    [InlineData(55.0, 180.1)]
    [InlineData(55.0, -180.1)]
    public void SerializedEvent_WithOutOfRangeCoordinates_DoesNotMatchSchema(double latitude, double longitude)
    {
        var payload = FullPayload with { Latitude = latitude, Longitude = longitude };

        // Схема ограничивает широту ±90 и долготу ±180: выход за границы — нарушение контракта.
        var json = JsonDocument.Parse(EventSerializer.Serialize(CreateEnvelope(payload)));
        var results = IncidentCreatedSchema.Evaluate(
            json.RootElement,
            new EvaluationOptions { OutputFormat = OutputFormat.List, RequireFormatValidation = true });

        Assert.False(results.IsValid);
    }

    [Fact]
    public void RoundTrip_PreservesIncidentFields()
    {
        var restored = EventSerializer.Deserialize<EventEnvelope<IncidentCreatedV1>>(
            EventSerializer.Serialize(CreateEnvelope(FullPayload)));

        Assert.Equal(IncidentCreatedV1.EventType, restored.EventType);
        Assert.Equal(FullPayload.IncidentId, restored.Payload.IncidentId);
        Assert.Equal(FullPayload.ReportId, restored.Payload.ReportId);
        Assert.Equal(FullPayload.ResidentId, restored.Payload.ResidentId);
        Assert.Equal(FullPayload.CategoryCode, restored.Payload.CategoryCode);
        Assert.Equal(FullPayload.AssetId, restored.Payload.AssetId);
        Assert.Equal(FullPayload.AttachmentIds, restored.Payload.AttachmentIds);
        Assert.Equal(FullPayload.RegisteredAt, restored.Payload.RegisteredAt);
    }

    [Fact]
    public void EventSchema_EnforcesEnvelopeFields()
    {
        // Схема события подключает конверт через $ref: без correlationId событие невалидно даже
        // при корректном payload. Тест подтверждает, что ссылка разрешается реестром схем.
        var json = JsonNode.Parse(EventSerializer.Serialize(CreateEnvelope(FullPayload)))!.AsObject();
        json.Remove("correlationId");

        using var document = JsonDocument.Parse(json.ToJsonString());
        var results = IncidentCreatedSchema.Evaluate(
            document.RootElement,
            new EvaluationOptions { OutputFormat = OutputFormat.List });

        Assert.False(results.IsValid);
    }

    private static EventEnvelope<IncidentCreatedV1> CreateEnvelope(IncidentCreatedV1 payload)
        => EventEnvelope<IncidentCreatedV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero));
}
