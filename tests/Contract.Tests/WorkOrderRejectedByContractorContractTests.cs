using System.Text.Json;
using Contracts.Events;
using Contracts.Events.WorkOrder;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>WorkOrderRejectedByContractor</c> v1 против
/// <c>contracts/dispatch/work-order-rejected-by-contractor.schema.json</c>.
/// </summary>
public class WorkOrderRejectedByContractorContractTests
{
    private static readonly JsonSchema Schema = TestContracts.Load(
        "dispatch/work-order-rejected-by-contractor.schema.json");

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

        Assert.Equal(EventTypeNames.WorkOrderRejectedByContractor, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
    }

    [Fact]
    public void SerializedEvent_WithEmptyReason_DoesNotMatchSchema()
    {
        var json = EventSerializer.Serialize(CreateEnvelope(FullPayload() with { Reason = string.Empty }));

        using var document = JsonDocument.Parse(json);
        var results = Schema.Evaluate(
            document.RootElement,
            new EvaluationOptions { OutputFormat = OutputFormat.List });

        Assert.False(results.IsValid);
    }

    private static EventEnvelope<WorkOrderRejectedByContractorV1> CreateEnvelope(
        WorkOrderRejectedByContractorV1 payload)
        => EventEnvelope<WorkOrderRejectedByContractorV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));

    private static WorkOrderRejectedByContractorV1 FullPayload()
        => new()
        {
            WorkOrderId = Guid.CreateVersion7(),
            ContractorId = Guid.CreateVersion7(),
            RejectedBy = Guid.CreateVersion7(),
            Reason = "Не наш профиль.",
            RejectedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        };
}
