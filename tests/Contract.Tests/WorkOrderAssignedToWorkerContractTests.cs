using Contracts.Events;
using Contracts.Events.WorkOrder;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>WorkOrderAssignedToWorker</c> v1 против
/// <c>contracts/dispatch/work-order-assigned-to-worker.schema.json</c>.
/// </summary>
public class WorkOrderAssignedToWorkerContractTests
{
    private static readonly JsonSchema Schema = TestContracts.Load(
        "dispatch/work-order-assigned-to-worker.schema.json");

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

        Assert.Equal(EventTypeNames.WorkOrderAssignedToWorker, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
    }

    private static EventEnvelope<WorkOrderAssignedToWorkerV1> CreateEnvelope(
        WorkOrderAssignedToWorkerV1 payload)
        => EventEnvelope<WorkOrderAssignedToWorkerV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));

    private static WorkOrderAssignedToWorkerV1 FullPayload()
        => new()
        {
            WorkOrderId = Guid.CreateVersion7(),
            ContractorId = Guid.CreateVersion7(),
            WorkerId = Guid.CreateVersion7(),
            TeamId = Guid.CreateVersion7(),
            AssignedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        };
}
