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
    public void Resolve_WorkOrderEvent_ReturnsWorkOrderTopic(string eventType)
    {
        var resolver = new EventTopicResolver();

        Assert.Equal(Topics.WorkOrderEvents, resolver.Resolve(eventType));
    }
}
