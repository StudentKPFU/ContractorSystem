using Testcontainers.PostgreSql;
using Xunit;

namespace Integration.Tests.Fixtures;

/// <summary>
/// Контейнер PostgreSQL с PostGIS для тестов, которым нужна настоящая база.
/// </summary>
/// <remarks>
/// Поднимается один раз на весь набор тестов: миграции создают таблицу <c>outbox</c>,
/// а каждый тест работает в своей транзакции и откатывает изменения.
/// </remarks>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("imresamu/postgis:17-3.5")
        // Каждый тестовый класс оставляет свой пул Npgsql; лимита в 100 соединений
        // на весь набор уже не хватает.
        .WithCommand("-c", "max_connections=300")
        .Build();

    /// <summary>Строка подключения к поднятой базе.</summary>
    public string ConnectionString => _container.GetConnectionString();

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        await _container.StartAsync();
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }
}
