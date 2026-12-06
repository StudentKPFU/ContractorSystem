using Contracts.Events;

namespace Contracts.Messaging.Kafka;

/// <summary>
/// Обработчик конкретного события. Живёт в слое Application сервиса.
/// </summary>
/// <remarks>
/// Обработчик меняет состояние через <c>DbContext</c> сервиса и не вызывает <c>SaveChanges</c>:
/// сохранение и коммит транзакции делает потребитель, чтобы отметка в <c>inbox</c> и бизнес-эффект
/// попали в одну транзакцию. Публикация новых событий идёт через тот же <c>DbContext</c>
/// (<c>IOutboxWriter</c>), поэтому «прочитать → изменить → опубликовать» тоже атомарно.
/// </remarks>
/// <typeparam name="TPayload">Контракт тела события.</typeparam>
public interface IEventHandler<TPayload>
    where TPayload : class, IEventContract
{
    /// <summary>Обрабатывает событие.</summary>
    /// <param name="envelope">Конверт события.</param>
    /// <param name="cancellationToken">Отмена обработки.</param>
    Task HandleAsync(EventEnvelope<TPayload> envelope, CancellationToken cancellationToken);
}
