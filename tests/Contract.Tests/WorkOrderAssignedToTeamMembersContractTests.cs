using Contracts.Events;
using Contracts.Events.WorkOrder;
using Json.Schema;
using Xunit;

namespace Contract.Tests;

/// <summary>
/// Событие <c>WorkOrderAssignedToTeamMembers</c> v1 против
/// <c>contracts/dispatch/work-order-assigned-to-team-members.schema.json</c>.
/// </summary>
public class WorkOrderAssignedToTeamMembersContractTests
{
    private static readonly JsonSchema Schema = TestContracts.Load(
        "dispatch/work-order-assigned-to-team-members.schema.json");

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

        Assert.Equal(EventTypeNames.WorkOrderAssignedToTeamMembers, envelope.EventType);
        Assert.Equal(1, envelope.EventVersion);
    }

    private static EventEnvelope<WorkOrderAssignedToTeamMembersV1> CreateEnvelope(
        WorkOrderAssignedToTeamMembersV1 payload)
        => EventEnvelope<WorkOrderAssignedToTeamMembersV1>.Create(
            payload,
            correlationId: Guid.CreateVersion7(),
            occurredAt: new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));

    private static WorkOrderAssignedToTeamMembersV1 FullPayload()
    {
        var leadWorkerId = Guid.CreateVersion7();

        return new WorkOrderAssignedToTeamMembersV1
        {
            WorkOrderId = Guid.CreateVersion7(),
            ContractorId = Guid.CreateVersion7(),
            TeamId = Guid.CreateVersion7(),
            WorkerIds = [leadWorkerId, Guid.CreateVersion7()],
            LeadWorkerId = leadWorkerId,
            AssignedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
        };
    }
}
