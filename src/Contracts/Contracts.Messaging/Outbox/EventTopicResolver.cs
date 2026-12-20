using Contracts.Events;

namespace Contracts.Messaging.Outbox;

/// <summary>
/// Соответствие событий топикам. Покрывает события, реализованные в <see cref="EventTypeNames"/>.
/// </summary>
/// <remarks>
/// Новый контракт события добавляет строку и сюда — иначе публикатор не сможет выбрать топик,
/// и событие уйдёт в очередь ошибок.
/// </remarks>
public sealed class EventTopicResolver : IEventTopicResolver
{
    private static readonly Dictionary<string, string> TopicsByEvent = new(StringComparer.Ordinal)
    {
        [EventTypeNames.IncidentCreated] = Topics.IncidentEvents,
        [EventTypeNames.ResidentDecisionReceived] = Topics.IncidentEvents,
        [EventTypeNames.IncidentClosed] = Topics.IncidentEvents,
        [EventTypeNames.WorkOrderAssigned] = Topics.WorkOrderEvents,
        [EventTypeNames.WorkOrderAccepted] = Topics.WorkOrderEvents,
        [EventTypeNames.WorkOrderRejectedByContractor] = Topics.WorkOrderEvents,
        [EventTypeNames.WorkOrderAssignedToWorker] = Topics.WorkOrderEvents,
        [EventTypeNames.WorkOrderAssignedToTeamMembers] = Topics.WorkOrderEvents,
        [EventTypeNames.WorkOrderAssignedToWholeCrew] = Topics.WorkOrderEvents,
        [EventTypeNames.WorkOrderWorkersReassigned] = Topics.WorkOrderEvents,
        [EventTypeNames.WorkStarted] = Topics.WorkOrderEvents,
        [EventTypeNames.WorkCompletionSubmitted] = Topics.WorkOrderEvents,
        [EventTypeNames.WorkCompletionRejected] = Topics.WorkOrderEvents,
        [EventTypeNames.WorkOrderClosed] = Topics.WorkOrderEvents,
        [EventTypeNames.ManualReviewOpened] = Topics.WorkOrderEvents,
        [EventTypeNames.ManualReviewDecisionRecorded] = Topics.WorkOrderEvents,
        [EventTypeNames.SlaViolationDetected] = Topics.WorkOrderEvents,
        [EventTypeNames.CatalogVersionPublished] = Topics.NsiCatalogEvents,
        [EventTypeNames.AttachmentUploaded] = Topics.AttachmentEvents,
    };

    /// <inheritdoc />
    public string Resolve(string eventType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);

        return TopicsByEvent.TryGetValue(eventType, out var topic)
            ? topic
            : throw new InvalidOperationException(
                $"Для события '{eventType}' не задан топик Kafka. Добавьте его в {nameof(EventTopicResolver)}.");
    }
}
