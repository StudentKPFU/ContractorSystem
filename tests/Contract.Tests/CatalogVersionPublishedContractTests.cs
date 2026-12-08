using System.Text.Json;
using System.Text.Json.Nodes;
using Contracts.Events;
using Contracts.Events.Catalog;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>CatalogVersionPublished</c> v1 против
/// <c>contracts/nsi/catalog-version-published.schema.json</c>.
/// </summary>
public class CatalogVersionPublishedContractTests
{
    private static readonly JsonSchema Schema =
        TestContracts.Load("nsi/catalog-version-published.schema.json");

    private static readonly CatalogVersionPublishedV1 Payload = new()
    {
        Scope = "Facilities",
        CatalogVersion = 7,
        Checksum = "9f2c4e8a1b3d5f60718293a4b5c6d7e8f90123456789abcdef0123456789abcd",
        PublishedBy = Guid.CreateVersion7(),
        PublishedAt = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero),
    };

    [Fact]
    public void SerializedEvent_MatchesCatalogVersionPublishedSchema()
    {
        var json = EventSerializer.Serialize(CreateEnvelope(Payload));

        TestContracts.AssertValid(Schema, json);
    }

    [Theory]
    [InlineData("Cities")]
    [InlineData("CoverageAreas")]
    [InlineData("Organizations")]
    [InlineData("Categories")]
    [InlineData("Facilities")]
    [InlineData("Employees")]
    [InlineData("Teams")]
    [InlineData("SLARules")]
    public void SerializedEvent_MatchesSchemaForEveryScope(string scope)
    {
        var json = EventSerializer.Serialize(CreateEnvelope(Payload with { Scope = scope }));

        TestContracts.AssertValid(Schema, json);
    }

    [Fact]
    public void SerializedEvent_WithUnknownScope_DoesNotMatchSchema()
    {
        var json = EventSerializer.Serialize(CreateEnvelope(Payload with { Scope = "Unknown" }));

        using var document = JsonDocument.Parse(json);
        var results = Schema.Evaluate(
            document.RootElement,
            new EvaluationOptions { OutputFormat = OutputFormat.List, RequireFormatValidation = true });

        Assert.False(results.IsValid);
    }

    [Fact]
    public void SerializedEvent_WithoutChecksum_DoesNotMatchSchema()
    {
        var json = JsonNode.Parse(EventSerializer.Serialize(CreateEnvelope(Payload)))!.AsObject();
        json["payload"]!.AsObject().Remove("checksum");

        using var document = JsonDocument.Parse(json.ToJsonString());
        var results = Schema.Evaluate(
            document.RootElement,
            new EvaluationOptions { OutputFormat = OutputFormat.List });

        Assert.False(results.IsValid);
    }

    private static EventEnvelope<CatalogVersionPublishedV1> CreateEnvelope(CatalogVersionPublishedV1 payload)
        => EventEnvelope<CatalogVersionPublishedV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));
}
