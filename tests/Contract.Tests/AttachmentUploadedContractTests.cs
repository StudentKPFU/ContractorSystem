using System.Text.Json;
using System.Text.Json.Nodes;
using Contracts.Events;
using Contracts.Events.Attachment;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>AttachmentUploaded</c> v1 против
/// <c>contracts/attachment/attachment-uploaded.schema.json</c>.
/// </summary>
public class AttachmentUploadedContractTests
{
    private static readonly JsonSchema Schema = TestContracts.Load("attachment/attachment-uploaded.schema.json");

    [Fact]
    public void SerializedEvent_MatchesSchema()
    {
        var json = EventSerializer.Serialize(CreateEnvelope(FullPayload()));

        TestContracts.AssertValid(Schema, json);
    }

    [Fact]
    public void SerializedEvent_WithoutTenantId_MatchesSchema()
    {
        // tenantId необязателен: в MVP город один, поле не заполняется и опускается сериализатором.
        var payload = FullPayload() with { TenantId = null };

        var json = EventSerializer.Serialize(CreateEnvelope(payload));

        TestContracts.AssertValid(Schema, json);
        Assert.DoesNotContain("tenantId", json, StringComparison.Ordinal);
    }

    [Fact]
    public void SerializedEvent_DoesNotExposeObjectKey()
    {
        var json = EventSerializer.Serialize(CreateEnvelope(FullPayload()));

        Assert.DoesNotContain("objectKey", json, StringComparison.Ordinal);
    }

    [Fact]
    public void EventSchema_EnforcesEnvelopeFields()
    {
        var json = JsonSerializer.Deserialize<JsonElement>(
            EventSerializer.Serialize(CreateEnvelope(FullPayload())));

        var withoutCorrelation = new JsonObject();
        foreach (var property in json.EnumerateObject())
        {
            if (property.NameEquals("correlationId"))
            {
                continue;
            }

            withoutCorrelation[property.Name] = JsonNode.Parse(property.Value.GetRawText());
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

        Assert.Equal(EventTypeNames.AttachmentUploaded, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
    }

    private static EventEnvelope<AttachmentUploadedV1> CreateEnvelope(AttachmentUploadedV1 payload)
        => EventEnvelope<AttachmentUploadedV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));

    private static AttachmentUploadedV1 FullPayload()
        => new()
        {
            AttachmentId = Guid.CreateVersion7(),
            OwnerId = Guid.CreateVersion7(),
            TenantId = Guid.CreateVersion7(),
            ContentType = "image/jpeg",
            SizeBytes = 2048,
            UploadedAt = new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero),
        };
}
