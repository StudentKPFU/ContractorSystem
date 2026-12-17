using Contracts.Events;
using Contracts.Events.WorkOrder;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>WorkStarted</c> v1 против <c>contracts/dispatch/work-started.schema.json</c>.
/// </summary>
public class WorkStartedContractTests
{
    private static readonly JsonSchema Schema = TestContracts.Load(
        "dispatch/work-started.schema.json");

    [Fact]
    public void SerializedGroupStart_MatchesSchema()
    {
        var payload = new WorkStartedV1
        {
            WorkOrderId = Guid.CreateVersion7(),
            StartedBy = Guid.CreateVersion7(),
            WorkerIds = [Guid.CreateVersion7(), Guid.CreateVersion7()],
            StartedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        };

        TestContracts.AssertValid(Schema, EventSerializer.Serialize(CreateEnvelope(payload)));
    }

    [Fact]
    public void SerializedSingleStart_MatchesSchemaWithoutWorkerIds()
    {
        var payload = new WorkStartedV1
        {
            WorkOrderId = Guid.CreateVersion7(),
            StartedBy = Guid.CreateVersion7(),
            StartedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        };

        TestContracts.AssertValid(Schema, EventSerializer.Serialize(CreateEnvelope(payload)));
    }

    [Fact]
    public void SerializedEvent_UsesCatalogNameAndVersion()
    {
        var envelope = CreateEnvelope(new WorkStartedV1
        {
            WorkOrderId = Guid.CreateVersion7(),
            StartedBy = Guid.CreateVersion7(),
            StartedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        });

        Assert.Equal(EventTypeNames.WorkStarted, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
    }

    private static EventEnvelope<WorkStartedV1> CreateEnvelope(WorkStartedV1 payload)
        => EventEnvelope<WorkStartedV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));
}
