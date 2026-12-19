using Contracts.Events;
using Contracts.Events.Incident;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>IncidentClosed</c> v1 против
/// <c>contracts/incident/incident-closed.schema.json</c>.
/// </summary>
public class IncidentClosedContractTests
{
    private static readonly JsonSchema Schema = TestContracts.Load(
        "incident/incident-closed.schema.json");

    [Fact]
    public void SerializedAutoTimeout_MatchesSchema()
    {
        var payload = new IncidentClosedV1
        {
            IncidentId = Guid.CreateVersion7(),
            CloseReason = "AutoTimeout",
            ClosedAt = new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero),
        };

        TestContracts.AssertValid(Schema, EventSerializer.Serialize(CreateEnvelope(payload)));
    }

    [Fact]
    public void SerializedConfirmation_ContainsConfirmerAndMatchesSchema()
    {
        var payload = new IncidentClosedV1
        {
            IncidentId = Guid.CreateVersion7(),
            CloseReason = "ResidentConfirmed",
            ClosedBy = Guid.CreateVersion7(),
            ClosedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        };

        var json = EventSerializer.Serialize(CreateEnvelope(payload));

        TestContracts.AssertValid(Schema, json);
        Assert.Contains("\"closedBy\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void SerializedEvent_UsesCatalogNameAndVersion()
    {
        var envelope = CreateEnvelope(new IncidentClosedV1
        {
            IncidentId = Guid.CreateVersion7(),
            CloseReason = "AutoTimeout",
            ClosedAt = new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero),
        });

        Assert.Equal(EventTypeNames.IncidentClosed, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
    }

    private static EventEnvelope<IncidentClosedV1> CreateEnvelope(IncidentClosedV1 payload)
        => EventEnvelope<IncidentClosedV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero));
}
