using System.Text.Json.Serialization;

namespace Contracts.Events.Incident;

/// <summary>
/// Тело события <c>IncidentCreated</c> v1: инцидент зарегистрирован.
/// </summary>
/// <remarks>
/// Схема — <c>contracts/incident/incident-created.schema.json</c>. Событие ключевое для Dispatch:
/// по нему выполняется маршрутизация (объект → зона) и поиск дубликатов (ADR-015).
/// </remarks>
public sealed record IncidentCreatedV1 : IEventContract
{
    /// <inheritdoc />
    public static string EventType => EventTypeNames.IncidentCreated;

    /// <inheritdoc />
    public static int EventVersion => 1;

    /// <summary>Идентификатор зарегистрированного инцидента.</summary>
    [JsonPropertyName("incidentId")]
    public required Guid IncidentId { get; init; }

    /// <summary>Идентификатор обращения, из которого создан инцидент.</summary>
    [JsonPropertyName("reportId")]
    public required Guid ReportId { get; init; }

    /// <summary>Идентификатор жителя из токена Keycloak.</summary>
    [JsonPropertyName("residentId")]
    public Guid? ResidentId { get; init; }

    /// <summary>Код категории инцидента из справочника NSI.</summary>
    [JsonPropertyName("categoryCode")]
    public required string CategoryCode { get; init; }

    /// <summary>Объект инфраструктуры из NSI. Необязателен: обращение может быть без объекта.</summary>
    [JsonPropertyName("assetId")]
    public Guid? AssetId { get; init; }

    /// <summary>Широта места инцидента.</summary>
    [JsonPropertyName("latitude")]
    public required double Latitude { get; init; }

    /// <summary>Долгота места инцидента.</summary>
    [JsonPropertyName("longitude")]
    public required double Longitude { get; init; }

    /// <summary>Вложения обращения. Фотографии необязательны, поэтому пустой список допустим.</summary>
    [JsonPropertyName("attachmentIds")]
    public IReadOnlyList<Guid> AttachmentIds { get; init; } = [];

    /// <summary>Вид объекта, выбранный жителем. Необязателен: подсказка маршрутизатору.</summary>
    [JsonPropertyName("assetKindCode")]
    public string? AssetKindCode { get; init; }

    /// <summary>Адрес текстом. Справочно, в маршрутизации не участвует.</summary>
    [JsonPropertyName("addressText")]
    public string? AddressText { get; init; }

    /// <summary>Момент регистрации инцидента.</summary>
    [JsonPropertyName("registeredAt")]
    public required DateTimeOffset RegisteredAt { get; init; }
}
