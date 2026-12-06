namespace Contracts.Messaging.Kafka;

/// <summary>
/// Описание зарегистрированного обработчика: по нему потребитель строит карту
/// «событие → адаптер» и определяет список топиков для подписки.
/// </summary>
/// <param name="EventType">Имя события из каталога.</param>
/// <param name="AdapterType">Тип адаптера, который умеет это событие обрабатывать.</param>
public sealed record EventHandlerDescriptor(string EventType, Type AdapterType);
