using Contracts.Events;
using Contracts.Events.WorkOrder;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>WorkOrderAssignedToWholeCrew</c> v1 против
/// <c>contracts/dispatch/work-order-assigned-to-whole-crew.schema.json</c>.
/// </summary>
public class WorkOrderAssignedToWholeCrewContractTests
{
    private static readonly JsonSchema Schema = TestContracts.Load(
        "dispatch/work-order-assigned-to-whole-crew.schema.json");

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

        Assert.Equal(EventTypeNames.WorkOrderAssignedToWholeCrew, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
    }

    private static EventEnvelope<WorkOrderAssignedToWholeCrewV1> CreateEnvelope(
        WorkOrderAssignedToWholeCrewV1 payload)
        => EventEnvelope<WorkOrderAssignedToWholeCrewV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));

    private static WorkOrderAssignedToWholeCrewV1 FullPayload()
    {
        var foremanId = Guid.CreateVersion7();

        return new WorkOrderAssignedToWholeCrewV1
        {
            WorkOrderId = Guid.CreateVersion7(),
            ContractorId = Guid.CreateVersion7(),
            TeamId = Guid.CreateVersion7(),
            ForemanId = foremanId,
            WorkerIds = [foremanId, Guid.CreateVersion7()],
            AssignedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        };
    }
}
