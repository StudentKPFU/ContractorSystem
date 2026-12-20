using System.Security.Claims;
using System.Text.Json;
using NotifyService.Application.Notifications;
using Xunit;

namespace Integration.Tests.Notify;

/// <summary>Проверяет маршрутизацию событий в SignalR-группы.</summary>
public sealed class NotificationRoutingTests
{
    private readonly FakePublisher _publisher = new();
    private readonly NotificationDirectory _directory = new();
    private readonly NotificationRoutingService _routing;

    public NotificationRoutingTests()
    {
        _routing = new NotificationRoutingService(_publisher, _directory);
    }

    [Fact]
    public async Task IncidentCreated_NotifiesResident()
    {
        var residentId = Guid.CreateVersion7();
        var incidentId = Guid.CreateVersion7();

        await RouteAsync("IncidentCreated", $$"""
            { "incidentId": "{{incidentId}}", "reportId": "{{Guid.CreateVersion7()}}", "residentId": "{{residentId}}" }
            """);

        var (Groups, Signal) = Assert.Single(_publisher.Calls);
        Assert.Equal(RecipientGroups.User(residentId), Assert.Single(Groups));
        Assert.Equal("IncidentCreated", Signal.Type);
        Assert.Equal(incidentId, Signal.EntityId);
    }

    [Fact]
    public async Task WorkOrderAssigned_NotifiesDispatcherOrganizationAndResident()
    {
        var residentId = Guid.CreateVersion7();
        var incidentId = Guid.CreateVersion7();
        var workOrderId = Guid.CreateVersion7();
        var contractorId = Guid.CreateVersion7();
        await RouteAsync("IncidentCreated", $$"""
            { "incidentId": "{{incidentId}}", "residentId": "{{residentId}}" }
            """);
        _publisher.Calls.Clear();

        await RouteAsync("WorkOrderAssigned", $$"""
            { "workOrderId": "{{workOrderId}}", "incidentId": "{{incidentId}}", "primaryIncidentId": "{{incidentId}}", "contractorId": "{{contractorId}}" }
            """);

        var (Groups, Signal) = Assert.Single(_publisher.Calls);
        Assert.Contains(RecipientGroups.OrganizationDispatchers(contractorId), Groups);
        Assert.Contains(RecipientGroups.User(residentId), Groups);
        Assert.Equal(workOrderId, Signal.EntityId);
    }

    [Fact]
    public async Task AssignmentToWorker_NotifiesWorkerAndOrganizationDispatcher()
    {
        var workOrderId = Guid.CreateVersion7();
        var contractorId = Guid.CreateVersion7();
        var workerId = Guid.CreateVersion7();
        await RouteAsync("WorkOrderAssigned", $$"""
            { "workOrderId": "{{workOrderId}}", "incidentId": "{{Guid.CreateVersion7()}}", "contractorId": "{{contractorId}}" }
            """);
        _publisher.Calls.Clear();

        await RouteAsync("WorkOrderAssignedToWorker", $$"""
            { "workOrderId": "{{workOrderId}}", "contractorId": "{{contractorId}}", "workerId": "{{workerId}}" }
            """);

        var (groups, _) = Assert.Single(_publisher.Calls);
        Assert.Contains(RecipientGroups.User(workerId), groups);
        Assert.Contains(RecipientGroups.OrganizationDispatchers(contractorId), groups);
    }

    [Fact]
    public async Task ManualReviewOpened_NotifiesCityAdminsAndDispatcher()
    {
        var workOrderId = Guid.CreateVersion7();
        var contractorId = Guid.CreateVersion7();
        var manualReviewId = Guid.CreateVersion7();
        await RouteAsync("WorkOrderAssigned", $$"""
            { "workOrderId": "{{workOrderId}}", "incidentId": "{{Guid.CreateVersion7()}}", "contractorId": "{{contractorId}}" }
            """);
        _publisher.Calls.Clear();

        await RouteAsync("ManualReviewOpened", $$"""
            { "manualReviewId": "{{manualReviewId}}", "workOrderId": "{{workOrderId}}", "incidentId": "{{Guid.CreateVersion7()}}" }
            """);

        var (Groups, Signal) = Assert.Single(_publisher.Calls);
        Assert.Contains(RecipientGroups.Role("CityAdmin"), Groups);
        Assert.Contains(RecipientGroups.OrganizationDispatchers(contractorId), Groups);
        Assert.Equal(manualReviewId, Signal.RelatedId);
    }

    [Fact]
    public async Task ManualReviewDecision_NotifiesPartiesAndNewContractor()
    {
        var residentId = Guid.CreateVersion7();
        var incidentId = Guid.CreateVersion7();
        var workOrderId = Guid.CreateVersion7();
        var oldContractorId = Guid.CreateVersion7();
        var newContractorId = Guid.CreateVersion7();
        var decidedBy = Guid.CreateVersion7();
        await RouteAsync("IncidentCreated", $$"""
            { "incidentId": "{{incidentId}}", "residentId": "{{residentId}}" }
            """);
        await RouteAsync("WorkOrderAssigned", $$"""
            { "workOrderId": "{{workOrderId}}", "incidentId": "{{incidentId}}", "contractorId": "{{oldContractorId}}" }
            """);
        _publisher.Calls.Clear();

        await RouteAsync("ManualReviewDecisionRecorded", $$"""
            {
              "manualReviewId": "{{Guid.CreateVersion7()}}",
              "workOrderId": "{{workOrderId}}",
              "incidentIds": [ "{{incidentId}}" ],
              "newContractorId": "{{newContractorId}}",
              "decidedBy": "{{decidedBy}}"
            }
            """);

        var (groups, _) = Assert.Single(_publisher.Calls);
        Assert.Contains(RecipientGroups.OrganizationDispatchers(oldContractorId), groups);
        Assert.Contains(RecipientGroups.OrganizationDispatchers(newContractorId), groups);
        Assert.Contains(RecipientGroups.Role("CityAdmin"), groups);
        Assert.Contains(RecipientGroups.User(residentId), groups);
    }

    [Fact]
    public void RecipientGroups_ForUser_IncludesUserRoleAndOrganizationGroups()
    {
        var employeeId = Guid.CreateVersion7();
        var organizationId = Guid.CreateVersion7();
        var dispatcher = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("employeeId", employeeId.ToString()),
            new Claim("organizationId", organizationId.ToString()),
            new Claim("roles", "Dispatcher"),
        ], "test"));

        var dispatcherGroups = RecipientGroups.ForUser(dispatcher);
        Assert.Contains(RecipientGroups.User(employeeId), dispatcherGroups);
        Assert.Contains(RecipientGroups.Role("Dispatcher"), dispatcherGroups);
        Assert.Contains(RecipientGroups.OrganizationDispatchers(organizationId), dispatcherGroups);
        Assert.DoesNotContain(RecipientGroups.OrganizationWorkers(organizationId), dispatcherGroups);

        var residentId = Guid.CreateVersion7();
        var resident = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("sub", residentId.ToString()),
            new Claim("roles", "Resident"),
        ], "test"));
        var residentGroups = RecipientGroups.ForUser(resident);
        Assert.Contains(RecipientGroups.User(residentId), residentGroups);
        Assert.Contains(RecipientGroups.Role("Resident"), residentGroups);
    }

    private async Task RouteAsync(string eventType, string payloadJson)
    {
        using var document = JsonDocument.Parse(payloadJson);
        await _routing.RouteAsync(eventType, document.RootElement);
    }

    private sealed class FakePublisher : INotificationSignalPublisher
    {
        public List<(IReadOnlyCollection<string> Groups, NotificationSignal Signal)> Calls { get; } = [];

        public Task PublishAsync(
            IReadOnlyCollection<string> groups,
            NotificationSignal signal,
            CancellationToken cancellationToken = default)
        {
            Calls.Add((groups, signal));
            return Task.CompletedTask;
        }
    }
}

