using System.Text.Json.Serialization;

namespace ContractorSystem.Web.Services;

/// <summary>Сигнал SignalR об изменении данных: клиент тихо перечитывает связанный экран.</summary>
/// <param name="Type">Тип события-источника из каталога событий.</param>
/// <param name="EntityId">Идентификатор основного агрегата события.</param>
/// <param name="RelatedId">Дополнительный идентификатор агрегата.</param>
public sealed record NotificationSignalDto(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("entityId")] Guid? EntityId = null,
    [property: JsonPropertyName("relatedId")] Guid? RelatedId = null);
