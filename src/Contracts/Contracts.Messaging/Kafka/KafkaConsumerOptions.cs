using Confluent.Kafka;

namespace Contracts.Messaging.Kafka;

/// <summary>
/// Настройки потребителя.
/// </summary>
public sealed class KafkaConsumerOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "KafkaConsumer";

    /// <summary>
    /// Имя consumer group. Оно же пишется в <c>inbox.consumer_name</c>.
    /// Значения для сервисов зафиксированы в <c>deploy/ci/contracts.yml</c>.
    /// </summary>
    public string GroupId { get; set; } = string.Empty;

    /// <summary>
    /// Откуда начинать, если у группы ещё нет сохранённого оффсета (первый запуск, истёк срок
    /// хранения оффсетов, пересоздан топик). <see cref="AutoOffsetReset.Earliest"/> — ничего не теряем,
    /// <see cref="AutoOffsetReset.Latest"/> — читаем только новые сообщения.
    /// </summary>
    public AutoOffsetReset AutoOffsetReset { get; set; } = AutoOffsetReset.Earliest;

    /// <summary>Сколько раз повторять обработку одного сообщения при временной ошибке.</summary>
    public int MaxAttempts { get; set; } = 3;

    /// <summary>Базовая пауза перед повтором; умножается на номер попытки.</summary>
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Предельное время между вызовами <c>Consume</c>. Если обработка займёт больше, брокер
    /// исключит участника из группы, и партиция уйдёт другой реплике.
    /// </summary>
    public TimeSpan MaxPollInterval { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Сколько ждать сообщение за один вызов <c>Consume</c>, чтобы реагировать на остановку.</summary>
    public TimeSpan PollTimeout { get; set; } = TimeSpan.FromMilliseconds(200);
}
