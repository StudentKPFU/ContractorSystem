using Contracts.Events;
using Contracts.Events.WorkOrder;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>WorkOrderClosed</c> v1 против <c>contracts/dispatch/work-order-closed.schema.json</c>.
/// </summary>
public class WorkOrderClosedContractTests
{
    private static readonly JsonSchema Schema = TestContracts.Load(
        "dispatch/work-order-closed.schema.json");

    [Fact]
    public void SerializedClosed_MatchesSchema()
    {
        var payload = new WorkOrderClosedV1
        {
            WorkOrderId = Guid.CreateVersion7(),
            IncidentId = Guid.CreateVersion7(),
            IncidentIds = [Guid.CreateVersion7(), Guid.CreateVersion7()],
            ClosedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
            ClosedBy = Guid.CreateVersion7(),
            CloseReason = "Resolved",
            AttachmentIds = [Guid.CreateVersion7()],
            CompletionId = Guid.CreateVersion7(),
        };

        TestContracts.AssertValid(Schema, EventSerializer.Serialize(CreateEnvelope(payload)));
    }

    [Fact]
    public void SerializedEvent_UsesCatalogNameAndVersion()
    {
        var envelope = CreateEnvelope(new WorkOrderClosedV1
        {
            WorkOrderId = Guid.CreateVersion7(),
            IncidentId = Guid.CreateVersion7(),
            IncidentIds = [Guid.CreateVersion7()],
            ClosedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
            CloseReason = "Cancelled",
            AttachmentIds = [],
        });

        Assert.Equal(EventTypeNames.WorkOrderClosed, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
    }

    private static EventEnvelope<WorkOrderClosedV1> CreateEnvelope(WorkOrderClosedV1 payload)
        => EventEnvelope<WorkOrderClosedV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));
}
