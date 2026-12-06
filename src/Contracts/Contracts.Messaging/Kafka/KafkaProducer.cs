using Confluent.Kafka;
using Microsoft.Extensions.Options;

namespace Contracts.Messaging.Kafka;

/// <summary>
/// Единственный продюсер сервиса: используется и публикатором Outbox, и потребителем для DLQ.
/// </summary>
/// <remarks>
/// Регистрируется как singleton: клиент Kafka потокобезопасен и держит соединение с брокером,
/// создавать его на каждое сообщение нельзя. Настройки берутся из общей секции <c>Kafka</c>,
/// поэтому публикатор и потребитель не могут смотреть в разные кластеры.
/// </remarks>
public sealed class KafkaProducer : IDisposable
{
    private readonly IProducer<string, string> _producer;

    /// <summary>Создаёт продюсера по общим настройкам подключения.</summary>
    /// <param name="options">Настройки подключения.</param>
    public KafkaProducer(IOptions<KafkaOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var kafka = options.Value;

        _producer = new ProducerBuilder<string, string>(new ProducerConfig
        {
            BootstrapServers = kafka.BootstrapServers,
            EnableIdempotence = true,
            Acks = Acks.All,

            // Ограничивает ожидание брокера: со значениями по умолчанию (300 секунд) зависший
            // брокер останавливает отправку всех остальных сообщений.
            MessageTimeoutMs = (int)kafka.MessageTimeout.TotalMilliseconds,
            RequestTimeoutMs = (int)kafka.RequestTimeout.TotalMilliseconds,
        }).Build();
    }

    /// <summary>Отправляет сообщение в топик.</summary>
    /// <param name="topic">Топик.</param>
    /// <param name="message">Сообщение: ключ партиции, значение и заголовки.</param>
    /// <param name="cancellationToken">Отмена ожидания подтверждения.</param>
    /// <returns>Результат отправки с номером партиции и оффсетом.</returns>
    public Task<DeliveryResult<string, string>> ProduceAsync(
        string topic,
        Message<string, string> message,
        CancellationToken cancellationToken)
        => _producer.ProduceAsync(topic, message, cancellationToken);

    /// <inheritdoc />
    public void Dispose()
    {
        // Досылаем то, что уже принято в буфер: иначе подтверждённые локально сообщения
        // могут не дойти до брокера при остановке сервиса.
        _producer.Flush(TimeSpan.FromSeconds(5));
        _producer.Dispose();
    }
}
