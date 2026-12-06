namespace Contracts.Messaging.Kafka;

/// <summary>
/// Нетипизированная обёртка над обработчиком: позволяет потребителю выбрать обработчик
/// по имени события, не зная тип тела на этапе компиляции.
/// </summary>
public interface IEventHandlerAdapter
{
    /// <summary>Имя события, которое обслуживает обработчик.</summary>
    string EventType { get; }

    /// <summary>Десериализует конверт и вызывает типизированный обработчик.</summary>
    /// <param name="json">Сообщение Kafka целиком.</param>
    /// <param name="cancellationToken">Отмена обработки.</param>
    /// <exception cref="System.Text.Json.JsonException">Сообщение не соответствует контракту.</exception>
    Task HandleAsync(string json, CancellationToken cancellationToken);
}
