using Contracts.Events;
using Contracts.Messaging.Outbox;
using Xunit;

namespace Integration.Tests.Outbox;

/// <summary>
/// События жизненного цикла наряда должны попадать в топик <c>work-order.events</c>.
/// </summary>
public sealed class EventTopicResolverTests
{
    [Theory]
    [InlineData(EventTypeNames.WorkOrderAssigned)]
    [InlineData(EventTypeNames.WorkOrderAccepted)]
    [InlineData(EventTypeNames.WorkOrderRejectedByContractor)]
    [InlineData(EventTypeNames.WorkOrderAssignedToWorker)]
    [InlineData(EventTypeNames.WorkOrderAssignedToTeamMembers)]
    [InlineData(EventTypeNames.WorkOrderAssignedToWholeCrew)]
    [InlineData(EventTypeNames.WorkOrderWorkersReassigned)]
    [InlineData(EventTypeNames.WorkStarted)]
    [InlineData(EventTypeNames.WorkCompletionSubmitted)]
    [InlineData(EventTypeNames.WorkCompletionRejected)]
    [InlineData(EventTypeNames.WorkOrderClosed)]
    [InlineData(EventTypeNames.SlaViolationDetected)]
    public void Resolve_WorkOrderEvent_ReturnsWorkOrderTopic(string eventType)
    {
        var resolver = new EventTopicResolver();

        Assert.Equal(Topics.WorkOrderEvents, resolver.Resolve(eventType));
    }

    [Theory]
    [InlineData(EventTypeNames.ResidentDecisionReceived)]
    [InlineData(EventTypeNames.IncidentClosed)]
    public void Resolve_IncidentEvent_ReturnsIncidentTopic(string eventType)
    {
        var resolver = new EventTopicResolver();

        Assert.Equal(Topics.IncidentEvents, resolver.Resolve(eventType));
    }
}
