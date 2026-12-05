using System.Globalization;
using Confluent.Kafka;
using Testcontainers.Kafka;
using Xunit;

namespace Integration.Tests.Fixtures;

/// <summary>
/// Контейнер Kafka для проверки публикации событий.
/// </summary>
/// <remarks>
/// Брокер поднимается в режиме KRaft в образе <c>apache/kafka</c>.
/// <see cref="KafkaContainer.GetBootstrapAddress"/> возвращает адрес в формате
/// <c>plaintext://host:port/</c>, который Confluent.Kafka не принимает: он ждёт
/// <c>host:port</c>. Метод <see cref="NormalizeBootstrapServers"/> приводит адрес к нужному виду.
/// </remarks>
public sealed class KafkaFixture : IAsyncLifetime
{
    private readonly KafkaContainer _container = new KafkaBuilder()
        .WithImage("apache/kafka:4.1.0")
        .Build();

    /// <summary>Адрес брокера для продюсеров и консьюмеров в формате <c>host:port</c>.</summary>
    public string BootstrapServers { get; private set; } = string.Empty;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        BootstrapServers = NormalizeBootstrapServers(_container.GetBootstrapAddress());
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }

    /// <summary>
    /// Приводит адрес брокера, полученный от Testcontainers, к формату <c>host:port</c>.
    /// </summary>
    /// <param name="address">Адрес вида <c>plaintext://host:port/</c>.</param>
    /// <returns>Адрес без схемы и завершающего слэша.</returns>
    public static string NormalizeBootstrapServers(string address)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(address);

        var withoutScheme = address.Contains("://", StringComparison.Ordinal)
            ? address[(address.IndexOf("://", StringComparison.Ordinal) + 3)..]
            : address;

        return withoutScheme.TrimEnd('/');
    }

    /// <summary>
    /// Читает сообщения указанного топика до появления нужного количества или таймаута.
    /// </summary>
    /// <param name="bootstrapServers">Адрес брокера в формате <c>host:port</c>.</param>
    /// <param name="topic">Топик.</param>
    /// <param name="count">Сколько сообщений ожидать.</param>
    /// <param name="cancellationToken">Отмена ожидания.</param>
    /// <returns>Прочитанные сообщения.</returns>
    public static async Task<IReadOnlyList<ConsumeResult<string, string>>> ConsumeAsync(
        string bootstrapServers,
        string topic,
        int count,
        CancellationToken cancellationToken)
    {
        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = bootstrapServers,
            GroupId = string.Create(CultureInfo.InvariantCulture, $"test-{Guid.NewGuid()}"),
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
        }).Build();

        consumer.Subscribe(topic);

        var received = new List<ConsumeResult<string, string>>();
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);

        while (received.Count < count && DateTimeOffset.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result = consumer.Consume(TimeSpan.FromMilliseconds(500));

            if (result is not null && !result.IsPartitionEOF)
            {
                received.Add(result);
            }
        }

        consumer.Unsubscribe();

        await Task.CompletedTask;

        return received;
    }
}
