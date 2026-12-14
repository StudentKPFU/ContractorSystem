using System.Text.Json.Serialization;

namespace Contracts.Events.WorkOrder;

/// <summary>
/// Тело события <c>WorkOrderAssigned</c> v1: наряд назначен ответственной организации.
/// </summary>
/// <remarks>
/// Схема — <c>contracts/dispatch/work-order-assigned.schema.json</c>. Поля категории, координат
/// и объекта — снимок на момент назначения. Интервал SLA (<c>slaInterval</c>) необязателен
/// в схеме, но заполняется для каждого назначенного наряда.
/// </remarks>
public sealed record WorkOrderAssignedV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.WorkOrderAssigned;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Идентификатор наряда.</summary>
    [JsonPropertyName("workOrderId")]
    public required Guid WorkOrderId { get; init; }

    /// <summary>Идентификатор инцидента, по которому назначен наряд.</summary>
    [JsonPropertyName("incidentId")]
    public required Guid IncidentId { get; init; }

    /// <summary>Первый инцидент группы, к которой относится наряд.</summary>
    [JsonPropertyName("primaryIncidentId")]
    public required Guid PrimaryIncidentId { get; init; }

    /// <summary>Код категории из справочника NSI.</summary>
    [JsonPropertyName("categoryCode")]
    public string? CategoryCode { get; init; }

    /// <summary>Объект инфраструктуры из NSI. Необязателен.</summary>
    [JsonPropertyName("assetId")]
    public Guid? AssetId { get; init; }

    /// <summary>Широта места инцидента.</summary>
    [JsonPropertyName("latitude")]
    public double? Latitude { get; init; }

    /// <summary>Долгота места инцидента.</summary>
    [JsonPropertyName("longitude")]
    public double? Longitude { get; init; }

    /// <summary>Ответственная организация.</summary>
    [JsonPropertyName("contractorId")]
    public required Guid ContractorId { get; init; }

    /// <summary>Версия каталога, по которой принято решение о назначении.</summary>
    [JsonPropertyName("projectionVersion")]
    public required long ProjectionVersion { get; init; }

    /// <summary>Момент назначения организации.</summary>
    [JsonPropertyName("assignedAt")]
    public required DateTimeOffset AssignedAt { get; init; }

    /// <summary>Запущенный интервал SLA.</summary>
    [JsonPropertyName("slaInterval")]
    public WorkOrderSlaIntervalV1? SlaInterval { get; init; }
}
