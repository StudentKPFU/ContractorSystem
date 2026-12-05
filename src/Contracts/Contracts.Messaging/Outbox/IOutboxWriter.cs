using Contracts.Events;

namespace Contracts.Messaging.Outbox;

/// <summary>
/// Записывает событие в Outbox в составе текущей транзакции.
/// </summary>
/// <remarks>
/// Метод не вызывает <c>SaveChanges</c>: запись сохраняется вместе с бизнес-изменением
/// одного агрегата в одной транзакции. Иначе событие могло бы уйти в Kafka без самого изменения
/// или наоборот — оба сценария нарушают ADR-002.
/// </remarks>
public interface IOutboxWriter
{
    /// <summary>Добавляет событие в Outbox текущего <c>DbContext</c>.</summary>
    /// <typeparam name="TPayload">Контракт тела события.</typeparam>
    /// <param name="envelope">Конверт события вместе с телом.</param>
    /// <param name="aggregateType">Тип агрегата из <see cref="AggregateTypes"/>.</param>
    /// <param name="aggregateId">
    /// Идентификатор агрегата; он же ключ партиционирования. Для uuid-агрегатов —
    /// строковое представление идентификатора, для справочников NSI — имя <c>scope</c>.
    /// </param>
    /// <exception cref="ArgumentException">Тип или идентификатор агрегата не задан.</exception>
    /// <exception cref="InvalidOperationException">
    /// Событие с таким <c>eventId</c> уже добавлено в контекст.
    /// </exception>
    void Enqueue<TPayload>(EventEnvelope<TPayload> envelope, string aggregateType, string aggregateId)
        where TPayload : class, IEventContract;
}
