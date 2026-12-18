using Contracts.Events;
using Contracts.Events.WorkOrder;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>SlaViolationDetected</c> v1 против
/// <c>contracts/dispatch/sla-violation-detected.schema.json</c>.
/// </summary>
public class SlaViolationDetectedContractTests
{
    private static readonly JsonSchema Schema = TestContracts.Load(
        "dispatch/sla-violation-detected.schema.json");

    [Fact]
    public void SerializedViolation_MatchesSchema()
    {
        var payload = new SlaViolationDetectedV1
        {
            ViolationId = Guid.CreateVersion7(),
            WorkOrderId = Guid.CreateVersion7(),
            SlaIntervalId = Guid.CreateVersion7(),
            ContractorId = Guid.CreateVersion7(),
            BreachType = "Reaction",
            DeadlineAt = new DateTimeOffset(2026, 12, 14, 12, 10, 0, TimeSpan.Zero),
            DetectedAt = new DateTimeOffset(2026, 12, 14, 12, 12, 0, TimeSpan.Zero),
            OverdueMinutes = 2,
        };

        TestContracts.AssertValid(Schema, EventSerializer.Serialize(CreateEnvelope(payload)));
    }

    [Fact]
    public void SerializedEvent_UsesCatalogNameAndVersion()
    {
        var envelope = CreateEnvelope(new SlaViolationDetectedV1
        {
            ViolationId = Guid.CreateVersion7(),
            WorkOrderId = Guid.CreateVersion7(),
            SlaIntervalId = Guid.CreateVersion7(),
            ContractorId = Guid.CreateVersion7(),
            BreachType = "Resolution",
            DeadlineAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
            DetectedAt = new DateTimeOffset(2026, 12, 14, 13, 0, 0, TimeSpan.Zero),
            OverdueMinutes = 60,
        });

        Assert.Equal(EventTypeNames.SlaViolationDetected, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
    }

    private static EventEnvelope<SlaViolationDetectedV1> CreateEnvelope(SlaViolationDetectedV1 payload)
        => EventEnvelope<SlaViolationDetectedV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 14, 12, 12, 0, TimeSpan.Zero));
}
