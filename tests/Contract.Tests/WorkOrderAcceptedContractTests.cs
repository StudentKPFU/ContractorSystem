using Contracts.Events;
using Contracts.Events.WorkOrder;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>WorkOrderAccepted</c> v1 против
/// <c>contracts/dispatch/work-order-accepted.schema.json</c>.
/// </summary>
public class WorkOrderAcceptedContractTests
{
    private static readonly JsonSchema Schema = TestContracts.Load("dispatch/work-order-accepted.schema.json");

    [Fact]
    public void SerializedEvent_MatchesSchema()
    {
        var json = EventSerializer.Serialize(CreateEnvelope(FullPayload()));

        TestContracts.AssertValid(Schema, json);
    }

    [Fact]
    public void SerializedEvent_UsesCatalogNameAndVersion()
    {
        var envelope = CreateEnvelope(FullPayload());

        Assert.Equal(EventTypeNames.WorkOrderAccepted, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
    }

    private static EventEnvelope<WorkOrderAcceptedV1> CreateEnvelope(WorkOrderAcceptedV1 payload)
        => EventEnvelope<WorkOrderAcceptedV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));

    private static WorkOrderAcceptedV1 FullPayload()
        => new()
        {
            WorkOrderId = Guid.CreateVersion7(),
            ContractorId = Guid.CreateVersion7(),
            AcceptedBy = Guid.CreateVersion7(),
            AcceptedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        };
}
