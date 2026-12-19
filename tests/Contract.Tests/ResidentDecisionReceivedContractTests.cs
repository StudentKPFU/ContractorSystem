using Contracts.Events;
using Contracts.Events.Incident;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>ResidentDecisionReceived</c> v1 против
/// <c>contracts/incident/resident-decision-received.schema.json</c>.
/// </summary>
public class ResidentDecisionReceivedContractTests
{
    private static readonly JsonSchema Schema = TestContracts.Load(
        "incident/resident-decision-received.schema.json");

    [Fact]
    public void SerializedRejection_MatchesSchema()
    {
        var payload = new ResidentDecisionReceivedV1
        {
            IncidentId = Guid.CreateVersion7(),
            SourceWorkOrderId = Guid.CreateVersion7(),
            ResidentId = Guid.CreateVersion7(),
            Decision = "Rejected",
            Comment = "Не прилегает плитка.",
            DecidedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        };

        TestContracts.AssertValid(Schema, EventSerializer.Serialize(CreateEnvelope(payload)));
    }

    [Fact]
    public void SerializedEvent_UsesCatalogNameAndVersion()
    {
        var envelope = CreateEnvelope(new ResidentDecisionReceivedV1
        {
            IncidentId = Guid.CreateVersion7(),
            SourceWorkOrderId = Guid.CreateVersion7(),
            ResidentId = Guid.CreateVersion7(),
            Decision = "Rejected",
            Comment = "Не прилегает плитка.",
            DecidedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        });

        Assert.Equal(EventTypeNames.ResidentDecisionReceived, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
    }

    private static EventEnvelope<ResidentDecisionReceivedV1> CreateEnvelope(
        ResidentDecisionReceivedV1 payload)
        => EventEnvelope<ResidentDecisionReceivedV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));
}
