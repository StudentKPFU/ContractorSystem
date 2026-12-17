using Contracts.Events;
using Contracts.Events.WorkOrder;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>WorkCompletionSubmitted</c> v1 против
/// <c>contracts/dispatch/work-completion-submitted.schema.json</c>.
/// </summary>
public class WorkCompletionSubmittedContractTests
{
    private static readonly JsonSchema Schema = TestContracts.Load(
        "dispatch/work-completion-submitted.schema.json");

    [Fact]
    public void SerializedReport_MatchesSchema()
    {
        var payload = new WorkCompletionSubmittedV1
        {
            WorkOrderId = Guid.CreateVersion7(),
            SubmittedBy = Guid.CreateVersion7(),
            LeadWorkerId = Guid.CreateVersion7(),
            AttachmentIds = [Guid.CreateVersion7(), Guid.CreateVersion7()],
            Note = "Работы выполнены",
            SubmittedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        };

        TestContracts.AssertValid(Schema, EventSerializer.Serialize(CreateEnvelope(payload)));
    }

    [Fact]
    public void SerializedReportWithoutAttachmentsAndNote_MatchesSchema()
    {
        var payload = new WorkCompletionSubmittedV1
        {
            WorkOrderId = Guid.CreateVersion7(),
            SubmittedBy = Guid.CreateVersion7(),
            AttachmentIds = [],
            SubmittedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        };

        TestContracts.AssertValid(Schema, EventSerializer.Serialize(CreateEnvelope(payload)));
    }

    [Fact]
    public void SerializedEvent_UsesCatalogNameAndVersion()
    {
        var envelope = CreateEnvelope(new WorkCompletionSubmittedV1
        {
            WorkOrderId = Guid.CreateVersion7(),
            SubmittedBy = Guid.CreateVersion7(),
            AttachmentIds = [],
            SubmittedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        });

        Assert.Equal(EventTypeNames.WorkCompletionSubmitted, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
    }

    private static EventEnvelope<WorkCompletionSubmittedV1> CreateEnvelope(
        WorkCompletionSubmittedV1 payload)
        => EventEnvelope<WorkCompletionSubmittedV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));
}
