using Testcontainers.Kafka;
using Testcontainers.PostgreSql;
using Xunit;

namespace Integration.Tests.Fixtures;

/// <summary>
/// Набор тестов, которым одновременно нужны база и брокер.
/// </summary>
[CollectionDefinition(Name)]
public sealed class MessagingCollection : ICollectionFixture<PostgresFixture>, ICollectionFixture<KafkaFixture>
{
    /// <summary>Имя набора.</summary>
    public const string Name = "messaging";
}
