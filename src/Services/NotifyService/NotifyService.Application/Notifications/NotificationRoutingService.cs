using System.Text.Json;

namespace NotifyService.Application.Notifications;

/// <summary>Преобразует событие Kafka в SignalR-сигналы и отправляет их нужным группам.</summary>
/// <param name="publisher">Отправка сигналов.</param>
/// <param name="directory">Связи, накопленные из событий.</param>
public sealed class NotificationRoutingService(
    INotificationSignalPublisher publisher,
    NotificationDirectory directory)
{
    /// <summary>Маршрутизирует событие в SignalR-группы.</summary>
    /// <param name="eventType">Тип события из конверта.</param>
    /// <param name="payload">Тело события.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    public async Task RouteAsync(
        string eventType,
        JsonElement payload,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);

        var groups = new HashSet<string>(StringComparer.Ordinal);
        var workOrderId = TryGetGuid(payload, "workOrderId");
        var incidentId = TryGetGuid(payload, "incidentId");
        var entityId = workOrderId
            ?? incidentId
            ?? TryGetGuid(payload, "reportId")
            ?? TryGetGuid(payload, "attachmentId")
            ?? TryGetGuid(payload, "penaltyId");
        Guid? relatedId = null;
        var contractorId = TryGetGuid(payload, "contractorId")
            ?? (workOrderId is { } orderId ? directory.FindWorkOrderContractor(orderId) : null);

        void AddUser(Guid? userId)
        {
            if (userId is { } id && id != Guid.Empty)
            {
                groups.Add(RecipientGroups.User(id));
            }
        }

        void AddResident(Guid? residentId) => AddUser(residentId);

        void AddResidentOfIncident(Guid? id)
        {
            if (id is { } incident)
            {
                AddUser(directory.FindIncidentResident(incident));
            }
        }

        void AddDispatcher(Guid? organizationId)
        {
            if (organizationId is { } id && id != Guid.Empty)
            {
                groups.Add(RecipientGroups.OrganizationDispatchers(id));
            }
        }

        void AddWorkers(Guid? organizationId)
        {
            if (organizationId is { } id && id != Guid.Empty)
            {
                groups.Add(RecipientGroups.OrganizationWorkers(id));
            }
        }

        void AddCityAdmins() => groups.Add(RecipientGroups.Role("CityAdmin"));

        UpdateDirectory(eventType, payload, workOrderId, incidentId);

        switch (eventType)
        {
            case "IncidentCreated":
                AddResident(TryGetGuid(payload, "residentId"));
                relatedId = TryGetGuid(payload, "reportId");
                break;

            case "IncidentRejected":
                AddResident(TryGetGuid(payload, "residentId"));
                break;

            case "ResidentDecisionReceived":
                AddResident(TryGetGuid(payload, "residentId"));
                groups.Add(RecipientGroups.Role("Dispatcher"));
                break;

            case "IncidentClosed":
                AddResidentOfIncident(incidentId);
                break;

            case "WorkOrderAssigned":
                AddDispatcher(contractorId);
                AddResidentOfIncident(incidentId);
                AddResident(workOrderId is { } assignedId ? directory.FindWorkOrderResident(assignedId) : null);
                relatedId = incidentId;
                break;

            case "WorkOrderAccepted":
                AddDispatcher(contractorId);
                break;

            case "WorkOrderRejectedByContractor":
                AddDispatcher(contractorId);
                AddCityAdmins();
                break;

            case "WorkOrderAssignedToWorker":
                AddDispatcher(contractorId);
                AddUser(TryGetGuid(payload, "workerId"));
                break;

            case "WorkOrderAssignedToTeamMembers":
            case "WorkOrderAssignedToWholeCrew":
                AddDispatcher(contractorId);
                foreach (var workerId in TryGetGuids(payload, "workerIds"))
                {
                    AddUser(workerId);
                }

                break;

            case "WorkOrderWorkersReassigned":
                AddDispatcher(contractorId);
                AddWorkers(contractorId);
                foreach (var workerId in TryGetGuids(payload, "workerIds"))
                {
                    AddUser(workerId);
                }

                break;

            case "WorkStarted":
                AddDispatcher(contractorId);
                AddResident(workOrderId is { } startedId ? directory.FindWorkOrderResident(startedId) : null);
                AddUser(TryGetGuid(payload, "startedBy"));
                foreach (var workerId in TryGetGuids(payload, "workerIds"))
                {
                    AddUser(workerId);
                }

                break;

            case "WorkCompletionSubmitted":
                AddDispatcher(contractorId);
                AddUser(TryGetGuid(payload, "submittedBy"));
                break;

            case "WorkCompletionRejected":
                AddWorkers(contractorId);
                AddDispatcher(contractorId);
                if (workOrderId is { } rejectedId)
                {
                    foreach (var workerId in directory.FindWorkOrderWorkers(rejectedId))
                    {
                        AddUser(workerId);
                    }
                }

                break;

            case "WorkOrderClosed":
                AddDispatcher(contractorId);
                AddWorkers(contractorId);
                if (workOrderId is { } closedId)
                {
                    AddResident(directory.FindWorkOrderResident(closedId));
                }

                foreach (var closedIncidentId in TryGetGuids(payload, "incidentIds"))
                {
                    AddResidentOfIncident(closedIncidentId);
                }

                AddResidentOfIncident(incidentId);
                break;

            case "SlaViolationDetected":
                AddDispatcher(contractorId);
                relatedId = TryGetGuid(payload, "violationId");
                break;

            case "ManualReviewOpened":
                AddDispatcher(contractorId);
                AddCityAdmins();
                relatedId = TryGetGuid(payload, "manualReviewId");
                break;

            case "ManualReviewDecisionRecorded":
                AddDispatcher(contractorId);
                AddWorkers(contractorId);
                AddDispatcher(TryGetGuid(payload, "newContractorId"));
                AddCityAdmins();
                AddUser(TryGetGuid(payload, "decidedBy"));
                if (workOrderId is { } decidedOrderId)
                {
                    AddResident(directory.FindWorkOrderResident(decidedOrderId));
                }

                foreach (var affectedIncidentId in TryGetGuids(payload, "incidentIds"))
                {
                    AddResidentOfIncident(affectedIncidentId);
                }

                relatedId = TryGetGuid(payload, "manualReviewId")
                    ?? TryGetGuid(payload, "resultWorkOrderId");
                break;

            default:
                break;
        }

        if (groups.Count == 0)
        {
            return;
        }

        await publisher.PublishAsync(
            groups,
            new NotificationSignal(eventType, entityId, relatedId),
            cancellationToken);
    }

    private void UpdateDirectory(
        string eventType,
        JsonElement payload,
        Guid? workOrderId,
        Guid? incidentId)
    {
        switch (eventType)
        {
            case "IncidentCreated":
                if (incidentId is { } createdIncidentId
                    && TryGetGuid(payload, "residentId") is { } residentId)
                {
                    directory.RememberIncidentResident(createdIncidentId, residentId);
                }

                break;

            case "WorkOrderAssigned":
                if (workOrderId is { } assignedOrderId)
                {
                    directory.RememberWorkOrder(
                        assignedOrderId,
                        TryGetGuid(payload, "contractorId") ?? Guid.Empty,
                        TryGetGuid(payload, "primaryIncidentId") ?? incidentId);
                }

                break;

            case "WorkOrderAccepted":
            case "WorkOrderRejectedByContractor":
                if (workOrderId is { } acceptedOrderId
                    && TryGetGuid(payload, "contractorId") is { } acceptedContractorId)
                {
                    directory.RememberWorkOrder(acceptedOrderId, acceptedContractorId);
                }

                break;

            case "WorkOrderAssignedToWorker":
                if (workOrderId is { } singleOrderId)
                {
                    directory.RememberWorkOrder(
                        singleOrderId,
                        TryGetGuid(payload, "contractorId") ?? Guid.Empty);
                    if (TryGetGuid(payload, "workerId") is { } workerId)
                    {
                        directory.RememberWorkers(singleOrderId, [workerId]);
                    }
                }

                break;

            case "WorkOrderAssignedToTeamMembers":
            case "WorkOrderAssignedToWholeCrew":
            case "WorkOrderWorkersReassigned":
                if (workOrderId is { } teamOrderId)
                {
                    directory.RememberWorkOrder(
                        teamOrderId,
                        TryGetGuid(payload, "contractorId") ?? Guid.Empty);
                    directory.RememberWorkers(teamOrderId, TryGetGuids(payload, "workerIds"));
                }

                break;

            default:
                break;
        }
    }

    private static Guid? TryGetGuid(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String
            && Guid.TryParse(value.GetString(), out var parsed)
            ? parsed
            : null;
    }

    private static List<Guid> TryGetGuids(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var result = new List<Guid>();

        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String
                && Guid.TryParse(item.GetString(), out var parsed))
            {
                result.Add(parsed);
            }
        }

        return result;
    }
}
