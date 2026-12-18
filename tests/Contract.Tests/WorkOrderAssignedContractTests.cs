using System.Text.Json;
using Contracts.Events;
using Contracts.Events.WorkOrder;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>WorkOrderAssigned</c> v1 против <c>contracts/dispatch/work-order-assigned.schema.json</c>.
/// </summary>
public class WorkOrderAssignedContractTests
{
    private static readonly JsonSchema Schema = TestContracts.Load("dispatch/work-order-assigned.schema.json");

    [Fact]
    public void SerializedEvent_MatchesSchema()
    {
        var json = EventSerializer.Serialize(CreateEnvelope(FullPayload()));

        TestContracts.AssertValid(Schema, json);
    }

    [Fact]
    public void SerializedEvent_WithSlaInterval_MatchesSchema()
    {
        var json = EventSerializer.Serialize(CreateEnvelope(FullPayload()));

        TestContracts.AssertValid(Schema, json);

        using var document = JsonDocument.Parse(json);
        var interval = document.RootElement.GetProperty("payload").GetProperty("slaInterval");

        Assert.Equal(1, interval.GetProperty("intervalIndex").GetInt32());
        Assert.Equal(
            new DateTimeOffset(2026, 12, 7, 13, 0, 0, TimeSpan.Zero),
            interval.GetProperty("reactionDeadline").GetDateTimeOffset());
    }

    [Fact]
    public void SerializedEvent_WithoutOptionalFields_MatchesSchema()
    {
        // assetId, categoryCode и координаты необязательны; сериализатор опускает null-поля.
        var payload = FullPayload() with
        {
            AssetId = null,
            CategoryCode = null,
            Latitude = null,
            Longitude = null,
            SlaInterval = null,
        };

        var json = EventSerializer.Serialize(CreateEnvelope(payload));

        TestContracts.AssertValid(Schema, json);
    }

    [Fact]
    public void EventSchema_EnforcesEnvelopeFields()
    {
        var json = JsonSerializer.Deserialize<JsonElement>(
            EventSerializer.Serialize(CreateEnvelope(FullPayload())));

        var withoutCorrelation = new System.Text.Json.Nodes.JsonObject();
        foreach (var property in json.EnumerateObject())
        {
            if (property.NameEquals("correlationId"))
            {
                continue;
            }

            withoutCorrelation[property.Name] = System.Text.Json.Nodes.JsonNode.Parse(property.Value.GetRawText());
        }

        using var document = JsonDocument.Parse(withoutCorrelation.ToJsonString());
        var results = Schema.Evaluate(
            document.RootElement,
            new EvaluationOptions { OutputFormat = OutputFormat.List });

        Assert.False(results.IsValid);
    }

    [Fact]
    public void SerializedEvent_UsesCatalogNameAndVersion()
    {
        var envelope = CreateEnvelope(FullPayload());

        Assert.Equal(EventTypeNames.WorkOrderAssigned, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
    }

    [Fact]
    public void SerializedEvent_WithProjectionVersionZero_DoesNotMatchSchema()
    {
        // В схеме projectionVersion >= 1: заглушка 0 недопустима.
        var payload = FullPayload() with { ProjectionVersion = 0 };

        using var document = JsonDocument.Parse(EventSerializer.Serialize(CreateEnvelope(payload)));
        var results = Schema.Evaluate(
            document.RootElement,
            new EvaluationOptions { OutputFormat = OutputFormat.List });

        Assert.False(results.IsValid);
    }

    private static EventEnvelope<WorkOrderAssignedV1> CreateEnvelope(WorkOrderAssignedV1 payload)
        => EventEnvelope<WorkOrderAssignedV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero));

    private static WorkOrderAssignedV1 FullPayload()
        => new()
        {
            WorkOrderId = Guid.CreateVersion7(),
            IncidentId = Guid.CreateVersion7(),
            PrimaryIncidentId = Guid.CreateVersion7(),
            CategoryCode = "WATER",
            AssetId = Guid.CreateVersion7(),
            Latitude = 55.75,
            Longitude = 37.61,
            ContractorId = Guid.CreateVersion7(),
            ProjectionVersion = 1,
            AssignedAt = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero),
            SlaInterval = new WorkOrderSlaIntervalV1
            {
                IntervalIndex = 1,
                SlaRuleId = Guid.CreateVersion7(),
                ReactionDeadline = new DateTimeOffset(2026, 12, 7, 13, 0, 0, TimeSpan.Zero),
                ResolutionDeadline = new DateTimeOffset(2026, 12, 7, 20, 0, 0, TimeSpan.Zero),
            },
        };
}
