using Xunit;

namespace Integration.Tests.Fixtures;

/// <summary>
/// Набор тестов, использующих общий контейнер PostgreSQL.
/// </summary>
[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    /// <summary>Имя набора.</summary>
    public const string Name = "postgres";
}

/// <summary>
/// Набор тестов, использующих общий контейнер Kafka.
/// </summary>
[CollectionDefinition(Name)]
public sealed class KafkaCollection : ICollectionFixture<KafkaFixture>
{
    /// <summary>Имя набора.</summary>
    public const string Name = "kafka";
}
