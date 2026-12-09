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

/// <summary>
/// Отдельная база для Incident Service.
/// </summary>
/// <remarks>
/// Схемы сервисов нельзя накатывать в одну базу: у Dispatch и Incident есть одноимённые общие
/// таблицы <c>outbox</c> и <c>inbox</c>, и вторая миграция упадёт на «relation already exists».
/// Свой набор даёт свой контейнер PostgreSQL.
/// </remarks>
[CollectionDefinition(Name)]
public sealed class IncidentCollection : ICollectionFixture<PostgresFixture>
{
    /// <summary>Имя набора.</summary>
    public const string Name = "incident";
}

/// <summary>
/// Отдельная база для тестов справочников NSI.
/// </summary>
[CollectionDefinition(Name)]
public sealed class NsiCollection : ICollectionFixture<PostgresFixture>
{
    /// <summary>Имя набора.</summary>
    public const string Name = "nsi";
}

/// <summary>
/// Отдельная база и MinIO для тестов File Storage.
/// </summary>
[CollectionDefinition(Name)]
public sealed class FileStorageCollection :
    ICollectionFixture<PostgresFixture>,
    ICollectionFixture<MinioFixture>
{
    /// <summary>Имя набора.</summary>
    public const string Name = "filestorage";
}

/// <summary>
/// Отдельные PostgreSQL и Kafka для тестов публикации событий Incident.
/// </summary>
[CollectionDefinition(Name)]
public sealed class IncidentMessagingCollection :
    ICollectionFixture<PostgresFixture>,
    ICollectionFixture<KafkaFixture>
{
    /// <summary>Имя набора.</summary>
    public const string Name = "incident-messaging";
}
