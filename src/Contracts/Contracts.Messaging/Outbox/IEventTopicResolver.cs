using Contracts.Events;

namespace Contracts.Messaging.Outbox;

/// <summary>
/// Определяет топик Kafka по типу события.
/// </summary>
/// <remarks>
/// Соответствие «событие → топик» задаётся атрибутом контракта, чтобы публикатор не содержал
/// условий по имени события. Перечень топиков и их владельцев — в каталоге событий.
/// </remarks>
public interface IEventTopicResolver
{
    /// <summary>Возвращает топик для события.</summary>
    /// <param name="eventType">Имя события из каталога.</param>
    /// <returns>Имя топика Kafka.</returns>
    /// <exception cref="InvalidOperationException">Для события не задан топик.</exception>
    string Resolve(string eventType);
}
