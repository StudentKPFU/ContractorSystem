using Contracts.Events;
using Contracts.Events.WorkOrder;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>WorkOrderWorkersReassigned</c> v1 против
/// <c>contracts/dispatch/work-order-workers-reassigned.schema.json</c>.
/// </summary>
public class WorkOrderWorkersReassignedContractTests
{
    private static readonly JsonSchema Schema = TestContracts.Load(
        "dispatch/work-order-workers-reassigned.schema.json");

    [Fact]
    public void SerializedEvent_MatchesSchema()
    {
        var json = EventSerializer.Serialize(CreateEnvelope(FullPayload()));

        TestContracts.AssertValid(Schema, json);
    }

    [Fact]
    public void SerializedWorkerOnlyEvent_MatchesSchemaWithoutOptionalFields()
    {
        var payload = new WorkOrderWorkersReassignedV1
        {
            WorkOrderId = Guid.CreateVersion7(),
            WorkerIds = [Guid.CreateVersion7()],
            ReassignedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        };

        var json = EventSerializer.Serialize(CreateEnvelope(payload));

        TestContracts.AssertValid(Schema, json);
    }

    [Fact]
    public void SerializedEvent_UsesCatalogNameAndVersion()
    {
        var envelope = CreateEnvelope(FullPayload());

        Assert.Equal(EventTypeNames.WorkOrderWorkersReassigned, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
    }

    private static EventEnvelope<WorkOrderWorkersReassignedV1> CreateEnvelope(
        WorkOrderWorkersReassignedV1 payload)
        => EventEnvelope<WorkOrderWorkersReassignedV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));

    private static WorkOrderWorkersReassignedV1 FullPayload()
        => new()
        {
            WorkOrderId = Guid.CreateVersion7(),
            WorkerIds = [Guid.CreateVersion7(), Guid.CreateVersion7()],
            LeadWorkerId = Guid.CreateVersion7(),
            TeamId = Guid.CreateVersion7(),
            ReassignedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        };
}
