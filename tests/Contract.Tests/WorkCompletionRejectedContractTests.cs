using Contracts.Events;
using Contracts.Events.WorkOrder;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>WorkCompletionRejected</c> v1 против
/// <c>contracts/dispatch/work-completion-rejected.schema.json</c>.
/// </summary>
public class WorkCompletionRejectedContractTests
{
    private static readonly JsonSchema Schema = TestContracts.Load(
        "dispatch/work-completion-rejected.schema.json");

    [Fact]
    public void SerializedEvent_MatchesSchema()
    {
        var payload = new WorkCompletionRejectedV1
        {
            WorkOrderId = Guid.CreateVersion7(),
            ReviewedBy = Guid.CreateVersion7(),
            Comments = "Не приложен акт",
            ReviewedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        };

        TestContracts.AssertValid(Schema, EventSerializer.Serialize(CreateEnvelope(payload)));
    }

    [Fact]
    public void SerializedEvent_UsesCatalogNameAndVersion()
    {
        var envelope = CreateEnvelope(new WorkCompletionRejectedV1
        {
            WorkOrderId = Guid.CreateVersion7(),
            ReviewedBy = Guid.CreateVersion7(),
            Comments = "Не приложен акт",
            ReviewedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        });

        Assert.Equal(EventTypeNames.WorkCompletionRejected, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
    }

    private static EventEnvelope<WorkCompletionRejectedV1> CreateEnvelope(
        WorkCompletionRejectedV1 payload)
        => EventEnvelope<WorkCompletionRejectedV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));
}
