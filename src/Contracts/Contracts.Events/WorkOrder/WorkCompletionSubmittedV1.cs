using System.Text.Json.Serialization;

namespace Contracts.Events.WorkOrder;

/// <summary>
/// Тело события <c>WorkCompletionSubmitted</c> v1: отправлен отчёт о выполнении работ.
/// </summary>
/// <remarks>
/// Схема — <c>contracts/dispatch/work-completion-submitted.schema.json</c>.
/// SLA продолжает идти до решения диспетчера; вложения передаются идентификаторами File Storage.
/// </remarks>
public sealed record WorkCompletionSubmittedV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.WorkCompletionSubmitted;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Идентификатор наряда.</summary>
    [JsonPropertyName("workOrderId")]
    public required Guid WorkOrderId { get; init; }

    /// <summary>Сотрудник, отправивший отчёт.</summary>
    [JsonPropertyName("submittedBy")]
    public required Guid SubmittedBy { get; init; }

    /// <summary>Главный группы или штатный бригадир; <c>null</c> для одиночного исполнителя.</summary>
    [JsonPropertyName("leadWorkerId")]
    public Guid? LeadWorkerId { get; init; }

    /// <summary>Идентификаторы вложений File Storage.</summary>
    [JsonPropertyName("attachmentIds")]
    public required IReadOnlyList<Guid> AttachmentIds { get; init; }

    /// <summary>Комментарий к отчёту.</summary>
    [JsonPropertyName("note")]
    public string? Note { get; init; }

    /// <summary>Момент отправки отчёта.</summary>
    [JsonPropertyName("submittedAt")]
    public required DateTimeOffset SubmittedAt { get; init; }
}
