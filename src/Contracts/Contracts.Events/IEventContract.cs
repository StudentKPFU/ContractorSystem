namespace Contracts.Events;

/// <summary>
/// Самодокументированный контракт события: тип и версия, под которыми он публикуется.
/// </summary>
/// <remarks>
/// Реализуется телом события (payload), а не конвертом: конверт берёт значения отсюда
/// при создании через <c>EventEnvelope&lt;TPayload&gt;.Create</c>.
/// </remarks>
public interface IEventContract
{
    /// <summary>Имя события из каталога.</summary>
    static abstract string EventType { get; }

    /// <summary>Версия контракта события, начиная с 1.</summary>
    static abstract int EventVersion { get; }
}
