namespace Contracts.Events;

/// <summary>
/// Сквозная корреляция обработки: один идентификатор на всю цепочку запроса и порождённых событий.
/// </summary>
public interface ICorrelationContext
{
    /// <summary>Идентификатор текущей цепочки обработки.</summary>
    Guid CorrelationId { get; }
}
