namespace Contracts.Events;

/// <summary>
/// Объявляет метаданные контракта события для генератора <c>Contracts.Generators</c>.
/// </summary>
/// <param name="name">Имя события из каталога.</param>
/// <param name="version">Версия контракта, начиная с 1.</param>
/// <param name="topic">Топик Kafka, в который публикуется событие.</param>
/// <param name="aggregateType">Тип агрегата, к которому относится событие.</param>
/// <remarks>
/// Атрибут — единственное место, где задаются метаданные контракта. Из него генератор создаёт
/// <see cref="IEventContract.EventType"/> и <see cref="IEventContract.EventVersion"/>,
/// <see cref="EventTypeNames"/> и <see cref="EventContracts"/>. Тип должен быть
/// <c>partial record</c> и реализовывать <see cref="IEventContract"/>.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class EventContractAttribute(
    string name,
    int version,
    string topic,
    string aggregateType) : Attribute
{
    /// <summary>Имя события из каталога.</summary>
    public string Name { get; } = name;

    /// <summary>Версия контракта, начиная с 1.</summary>
    public int Version { get; } = version;

    /// <summary>Топик Kafka, в который публикуется событие.</summary>
    public string Topic { get; } = topic;

    /// <summary>Тип агрегата, к которому относится событие.</summary>
    public string AggregateType { get; } = aggregateType;
}
