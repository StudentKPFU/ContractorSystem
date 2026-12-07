using Npgsql;

namespace Integration.Tests.Fixtures;

/// <summary>
/// Создаёт отдельную базу внутри тестового контейнера PostgreSQL.
/// </summary>
/// <remarks>
/// Схемы сервисов нельзя накатывать в одну базу: у Incident и Dispatch есть одноимённые общие
/// таблицы <c>outbox</c> и <c>inbox</c>, и вторая миграция упадёт на «relation already exists».
/// Отдельная база на сервис решает это без второго контейнера.
/// </remarks>
internal static class PostgresDatabase
{
    /// <summary>Создаёт базу и возвращает строку подключения к ней.</summary>
    /// <param name="baseConnectionString">Строка подключения к базе <c>postgres</c> в контейнере.</param>
    /// <param name="databaseName">Имя создаваемой базы.</param>
    /// <param name="cancellationToken">Отмена операции.</param>
    /// <returns>Строка подключения к новой базе.</returns>
    public static async Task<string> CreateAsync(
        string baseConnectionString,
        string databaseName,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseConnectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseName);

        var builder = new NpgsqlConnectionStringBuilder(baseConnectionString)
        {
            Database = "postgres",
        };

        await using (var connection = new NpgsqlConnection(builder.ConnectionString))
        {
            await connection.OpenAsync(cancellationToken);

            await using var command = connection.CreateCommand();
            command.CommandText = $"create database \"{databaseName}\"";
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        builder.Database = databaseName;
        return builder.ConnectionString;
    }
}
